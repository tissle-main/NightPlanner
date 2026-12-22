using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using NightPlanner.Api.Features.Auth;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.DataGen;

namespace NightPlanner.Api.IntegrationTests.Auth;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class AuthenticationTests(ApiFactory thisFactory)
{
    #region Static
    private static readonly Uri SitesUri = new("/api/sites", UriKind.Relative);
    private static readonly Uri TokenUri = new("/api/auth/token", UriKind.Relative);

    private static async Task<HttpResponseMessage> GetSitesAsync(HttpClient client, string token, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, SitesUri);
        request.Headers.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token);
        return await client.SendAsync(request, cancellationToken);
    }
    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        return problem?.Extensions[DomainExceptionHandler.CodeExtension] is JsonElement code ? code.GetString() : null;
    }
    #endregion

    #region Instance
    private readonly HttpClient client = thisFactory.CreateClient();

    [Test]
    public async Task Request_WithoutToken_IsRejected(CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(SitesUri, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await ReadCodeAsync(response, cancellationToken)).IsEqualTo(ErrorHandling.UnauthenticatedCode);
    }

    [Test]
    [Arguments("planner", Roles.Planner)]
    [Arguments("pi-01", Roles.PrincipalInvestigator)]
    [Arguments("operator", Roles.Operator)]
    [Arguments("analyst", Roles.Analyst)]
    public async Task DemoUser_ReceivesWorkingToken(string userId, string role, CancellationToken cancellationToken)
    {
        //Arrange
        List<DemoUser>? users = await this.client.GetFromJsonAsync<List<DemoUser>>("/api/auth/demo-users", cancellationToken);

        //Act
        HttpResponseMessage tokenResponse = await this.client.PostAsJsonAsync(TokenUri, new TokenRequest(userId), cancellationToken);
        TokenResponse? token = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        HttpResponseMessage response = await GetSitesAsync(this.client, token!.AccessToken, cancellationToken);

        //Assert
        await Assert.That(users!.Contains(new DemoUser(userId, role))).IsTrue();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("nobody")]
    [Arguments(null)]
    public async Task UnknownUser_ReceivesNoToken(string? userId, CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.PostAsJsonAsync(TokenUri, new TokenRequest(userId), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await ReadCodeAsync(response, cancellationToken)).IsEqualTo(AuthEndpoints.DemoUserUnknownCode);
    }

    [Test]
    public async Task Token_SignedWithAnotherKey_IsRejected(CancellationToken cancellationToken)
    {
        //Arrange
        await using WebApplicationFactory<Program> other = thisFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Auth:SigningKey", new string('k', JwtSigningKey.MinSizeBytes));
        });
        AccessToken token = other.Services.GetRequiredService<TokenIssuer>().Issue("planner", Roles.Planner);

        //Act
        HttpResponseMessage response = await GetSitesAsync(this.client, token.Value, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Token_StopsWorking_WhenItExpires(CancellationToken cancellationToken)
    {
        //Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2027, 1, 11, 0, 0, 0, TimeSpan.Zero));
        await using WebApplicationFactory<Program> factory = thisFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(timeProvider);
            });
        });
        HttpClient timedClient = factory.CreateClient();
        AccessToken token = factory.Services.GetRequiredService<TokenIssuer>().Issue("planner", Roles.Planner);

        //Act
        timeProvider.Advance(TimeSpan.FromMinutes(AuthOptions.DefaultTokenLifetimeMinutes - 1));
        HttpResponseMessage before = await GetSitesAsync(timedClient, token.Value, cancellationToken);
        timeProvider.Advance(TimeSpan.FromMinutes(1));
        HttpResponseMessage after = await GetSitesAsync(timedClient, token.Value, cancellationToken);

        //Assert
        await Assert.That(before.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShortSigningKey_StopsStartup()
    {
        //Arrange
        await using WebApplicationFactory<Program> factory = thisFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Auth:SigningKey", new string('k', JwtSigningKey.MinSizeBytes - 1));
        });

        //Assert
        await Assert.That(HttpClient?() => factory.CreateClient()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task DemoEndpoints_AreAbsent_WhenDisabled(CancellationToken cancellationToken)
    {
        //Arrange
        await using WebApplicationFactory<Program> factory = thisFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Auth:DemoUsersEnabled", "false");
        });

        //Act
        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(TokenUri, new TokenRequest("planner"), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task OnlyAuthEndpoints_AreAnonymousUnderApi()
    {
        //Arrange
        EndpointDataSource endpoints = thisFactory.Services.GetRequiredService<EndpointDataSource>();

        //Act
        IEnumerable<RouteEndpoint> routes = endpoints.Endpoints.OfType<RouteEndpoint>();
        IEnumerable<RouteEndpoint> anonymousRoutes = routes.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null);
        IEnumerable<string> paths = anonymousRoutes.Select(e => e.RoutePattern.RawText!.TrimStart('/'));
        IEnumerable<string> anonymous = paths.Where(p => p.StartsWith("api/", StringComparison.Ordinal)).Order(StringComparer.Ordinal);

        //Assert
        await Assert.That(string.Join(' ', anonymous)).IsEqualTo("api/auth/demo-users api/auth/token");
    }

    [Test]
    public async Task DemoInvestigators_OwnGeneratedPrograms()
    {
        //Arrange
        DataSet data = DataGenerator.Generate(new GenerationOptions(DataScale.Small, GenerationOptions.DefaultSeed, GenerationOptions.DefaultDate));
        IEnumerable<string> investigators = DemoUsers.All.Where(u => u.Role == Roles.PrincipalInvestigator).Select(u => u.UserId);

        //Act
        List<string> withoutPrograms = investigators.Except(data.Programs.Select(p => p.PrincipalInvestigatorId)).ToList();

        //Assert
        await Assert.That(withoutPrograms.Count).IsEqualTo(0);
    }
    #endregion
}