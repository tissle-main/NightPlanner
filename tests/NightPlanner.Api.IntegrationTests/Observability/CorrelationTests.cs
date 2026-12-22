using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.IntegrationTests.Fakes;

namespace NightPlanner.Api.IntegrationTests.Observability;

public sealed class CorrelationTests
{
    #region Static
    private const string TraceId = "0af7651916cd43dd8448eb211c80319c";

    private static async Task<WebApplication> StartHostAsync(LogCollector logs, CancellationToken cancellationToken)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.AddApiLogging();
        builder.Logging.AddProvider(logs);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddErrorHandling();

        WebApplication app = builder.Build();
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseErrorHandling();
        app.MapGet("/ok", static string() => "ok");
        app.MapGet("/unexpected", static void() =>
        {
            throw new InvalidOperationException("Something broke.");
        });
        await app.StartAsync(cancellationToken);
        return app;
    }
    #endregion

    #region Instance
    [Test]
    public async Task EveryResponse_HasItsOwnCorrelationId(CancellationToken cancellationToken)
    {
        //Arrange
        using LogCollector logs = new();
        await using WebApplication app = await StartHostAsync(logs, cancellationToken);
        HttpClient client = app.GetTestClient();
        Uri uri = new("/ok", UriKind.Relative);

        //Act
        HttpResponseMessage first = await client.GetAsync(uri, cancellationToken);
        HttpResponseMessage second = await client.GetAsync(uri, cancellationToken);
        string firstId = first.Headers.GetValues(CorrelationId.HeaderName).Single();
        string secondId = second.Headers.GetValues(CorrelationId.HeaderName).Single();

        //Assert
        await Assert.That(firstId.Length).IsEqualTo(TraceId.Length);
        await Assert.That(secondId).IsNotEqualTo(firstId);
    }

    [Test]
    public async Task FailedRequest_HasOneCorrelationIdInHeaderBodyAndLogs(CancellationToken cancellationToken)
    {
        //Arrange
        using LogCollector logs = new();
        await using WebApplication app = await StartHostAsync(logs, cancellationToken);
        using HttpRequestMessage request = new(HttpMethod.Get, "/unexpected");
        request.Headers.Add("traceparent", $"00-{TraceId}-b7ad6b7169203331-01");

        //Act
        HttpResponseMessage response = await app.GetTestClient().SendAsync(request, cancellationToken);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        LogEntry error = logs.Entries.Single(e => e.Level == LogLevel.Error);
        LogEntry completed = logs.Entries.Single(e => e.Message.StartsWith("GET /unexpected responded 500", StringComparison.Ordinal));

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(response.Headers.GetValues(CorrelationId.HeaderName).Single()).IsEqualTo(TraceId);
        await Assert.That(problem?.Extensions["traceId"]?.ToString()).IsEqualTo(TraceId);
        await Assert.That(error.TraceId).IsEqualTo(TraceId);
        await Assert.That(completed.TraceId).IsEqualTo(TraceId);
    }
    #endregion
}