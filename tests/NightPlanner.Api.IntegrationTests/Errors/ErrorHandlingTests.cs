using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.IntegrationTests.Errors;

/// <remarks>
/// The API has no endpoint yet that runs a domain operation, so the tests host the same error pipeline
/// (<see cref="ErrorHandling"/>) with endpoints that throw.
/// </remarks>
public sealed class ErrorHandlingTests
{
    #region Static
    private const string ProblemContentType = "application/problem+json";

    private static async Task<WebApplication> StartHostAsync(CancellationToken cancellationToken)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddErrorHandling();
        WebApplication app = builder.Build();
        app.UseErrorHandling();
        app.MapGet("/domain/{kind}", static void(DomainErrorKind kind) =>
        {
            throw new DomainException(ErrorCodes.QuotaExceeded, "Program 1 has 30 minutes left, 60 requested.", kind);
        });
        app.MapGet("/unexpected", static void() =>
        {
            throw new InvalidOperationException("Connection string with a secret.");
        });
        await app.StartAsync(cancellationToken);
        return app;
    }
    private static async Task<(HttpResponseMessage Response, ProblemDetails? Problem)> GetProblemAsync(WebApplication app, string path, CancellationToken cancellationToken)
    {
        HttpClient client = app.GetTestClient();
        HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        return (response, problem);
    }
    private static string? GetExtension(ProblemDetails? problem, string name)
    {
        return problem is not null && problem.Extensions.TryGetValue(name, out object? value) && value is JsonElement element ? element.GetString() : null;
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(DomainErrorKind.Validation, HttpStatusCode.UnprocessableEntity)]
    [Arguments(DomainErrorKind.Conflict, HttpStatusCode.Conflict)]
    [Arguments(DomainErrorKind.NotFound, HttpStatusCode.NotFound)]
    public async Task DomainException_ReturnsProblemWithCode(DomainErrorKind kind, HttpStatusCode expectedStatus, CancellationToken cancellationToken)
    {
        //Arrange
        await using WebApplication app = await StartHostAsync(cancellationToken);

        //Act
        (HttpResponseMessage response, ProblemDetails? problem) = await GetProblemAsync(app, $"/domain/{kind}", cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo(ProblemContentType);
        await Assert.That(problem?.Status).IsEqualTo((int)expectedStatus);
        await Assert.That(problem?.Type).IsEqualTo($"{DomainExceptionHandler.TypeBaseUri}quota-exceeded");
        await Assert.That(problem?.Detail).IsEqualTo("Program 1 has 30 minutes left, 60 requested.");
        await Assert.That(GetExtension(problem, DomainExceptionHandler.CodeExtension)).IsEqualTo(ErrorCodes.QuotaExceeded);
        await Assert.That(GetExtension(problem, "traceId")).IsNotNull();
    }

    [Test]
    public async Task UnexpectedException_ReturnsProblemWithoutCodeAndDetails(CancellationToken cancellationToken)
    {
        //Arrange
        await using WebApplication app = await StartHostAsync(cancellationToken);

        //Act
        (HttpResponseMessage response, ProblemDetails? problem) = await GetProblemAsync(app, "/unexpected", cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo(ProblemContentType);
        await Assert.That(problem?.Detail).IsNull();
        await Assert.That(GetExtension(problem, DomainExceptionHandler.CodeExtension)).IsNull();
        await Assert.That(GetExtension(problem, "traceId")).IsNotNull();
    }

    [Test]
    public async Task UnknownRoute_ReturnsProblem(CancellationToken cancellationToken)
    {
        //Arrange
        await using WebApplication app = await StartHostAsync(cancellationToken);

        //Act
        (HttpResponseMessage response, ProblemDetails? problem) = await GetProblemAsync(app, "/missing", cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo(ProblemContentType);
        await Assert.That(problem?.Status).IsEqualTo((int)HttpStatusCode.NotFound);
    }
    #endregion
}