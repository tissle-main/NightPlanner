using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.IntegrationTests.Auth;

public sealed class RoleAuthorizationTests
{
    [Test]
    [Arguments(Roles.Planner, HttpStatusCode.OK)]
    [Arguments(Roles.PrincipalInvestigator, HttpStatusCode.Forbidden)]
    [Arguments(Roles.Operator, HttpStatusCode.Forbidden)]
    [Arguments(Roles.Analyst, HttpStatusCode.Forbidden)]
    public async Task PlannerEndpoint_AcceptsOnlyPlanner(string role, HttpStatusCode expectedStatus, CancellationToken cancellationToken)
    {
        //Arrange
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddErrorHandling();
        builder.Services.AddApiSecurity(builder.Configuration);

        await using WebApplication app = builder.Build();
        app.UseErrorHandling();
        app.UseApiSecurity();
        RouteHandlerBuilder endpoint = app.MapGet("/planner", static Ok<bool>() => TypedResults.Ok(true));
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        await app.StartAsync(cancellationToken);

        AccessToken token = app.Services.GetRequiredService<TokenIssuer>().Issue("user", role);
        HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token.Value);

        //Act
        HttpResponseMessage response = await client.GetAsync(new Uri("/planner", UriKind.Relative), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        if(expectedStatus == HttpStatusCode.Forbidden)
        {
            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
            await Assert.That(problem?.Extensions[DomainExceptionHandler.CodeExtension]?.ToString()).IsEqualTo(ErrorHandling.ForbiddenCode);
        }
    }
}