using System.Text.Json;
using NightPlanner.Api.IntegrationTests.Infrastructure;

namespace NightPlanner.Api.IntegrationTests.Errors;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ErrorContractTests(ApiFactory thisFactory)
{
    [Test]
    [Arguments("/api/auth/demo-users", "get", "200")]
    [Arguments("/api/auth/token", "post", "200,422")]
    [Arguments("/api/availability", "get", "200,403,404,422")]
    [Arguments("/api/instruments", "get", "200")]
    [Arguments("/api/instruments/{id}", "get", "200,404")]
    [Arguments("/api/sites", "get", "200")]
    [Arguments("/api/sites/{id}", "get", "200,404")]
    [Arguments("/api/telescopes", "get", "200")]
    [Arguments("/api/telescopes/{id}", "get", "200,404")]
    [Arguments("/api/programs", "get", "200,422")]
    [Arguments("/api/programs/{id}", "get", "200,404")]
    [Arguments("/api/plans/{planId}", "get", "200,403,404")]
    [Arguments("/api/plans/{planId}/unscheduled", "get", "200,403,404,422")]
    [Arguments("/api/sites/{siteId}/nights/{date}/plans", "post", "201,403,404,409,422")]
    [Arguments("/api/plans/{planId}/publish", "post", "200,403,404,409,422")]
    [Arguments("/api/plans/{planId}/assignments", "patch", "200,403,404,409,422")]
    [Arguments("/api/sites/{siteId}/nights/{date}/plan", "get", "200,404")]
    [Arguments("/api/reports/telescope-utilization", "get", "200,403,422")]
    [Arguments("/api/reports/program-quotas", "get", "200,403,422")]
    [Arguments("/api/schedule-imports/validate", "post", "200,400,403,413,422")]
    public async Task Document_ListsEveryResponse(string path, string method, string expected, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateClient();

        //Act
        string body = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), cancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);
        IEnumerable<string> statuses = operation.GetProperty("responses").EnumerateObject().Select(r => r.Name);
        string responses = string.Join(',', statuses.Order(StringComparer.Ordinal));

        //Assert
        await Assert.That(responses).IsEqualTo(expected);
    }
}