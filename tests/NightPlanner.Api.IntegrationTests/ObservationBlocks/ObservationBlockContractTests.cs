using System.Text.Json;
using NightPlanner.Api.IntegrationTests.Infrastructure;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ObservationBlockContractTests(ApiFactory thisFactory)
{
    #region Instance
    private async Task<JsonElement> GetOperationAsync(string path, string method, CancellationToken cancellationToken)
    {
        using HttpClient client = thisFactory.CreateClient();
        string body = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), cancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement paths = document.RootElement.GetProperty("paths");
        return paths.GetProperty(path).GetProperty(method).Clone();
    }

    [Test]
    [Arguments("/api/programs/{programId}/observation-blocks", "post", "201,403,404,422")]
    [Arguments("/api/observation-blocks/{id}/dependencies", "put", "200,403,404,409,422")]
    [Arguments("/api/observation-blocks/{id}/withdraw", "post", "200,403,404,409")]
    [Arguments("/api/observation-blocks", "get", "200,404,422")]
    [Arguments("/api/observation-blocks/{id}", "get", "200,404")]
    public async Task Document_ListsEveryResponse(string path, string method, string expected, CancellationToken cancellationToken)
    {
        //Act
        JsonElement operation = await GetOperationAsync(path, method, cancellationToken);
        IEnumerable<string> statuses = operation.GetProperty("responses").EnumerateObject().Select(r => r.Name);
        string responses = string.Join(',', statuses.Order(StringComparer.Ordinal));

        //Assert
        await Assert.That(responses).IsEqualTo(expected);
    }

    [Test]
    public async Task Document_NamesListParametersInCamelCase(CancellationToken cancellationToken)
    {
        //Act
        JsonElement operation = await GetOperationAsync("/api/observation-blocks", "get", cancellationToken);
        IEnumerable<string?> parameters = operation.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString());
        string names = string.Join(',', parameters);

        //Assert
        await Assert.That(names).IsEqualTo("programId,status,targetId,timeCritical,satisfiableBy,sort,page,pageSize");
    }
    #endregion
}