using System.Net.Http.Json;
using System.Text.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

internal static class ObservationBlockRequests
{
    public static Task<HttpResponseMessage> SubmitAsync(
        this HttpClient client,
        int programId,
        IReadOnlyList<NewObservationBlock> blocks,
        CancellationToken cancellationToken
    )
    {
        string path = FormattableString.Invariant($"/api/programs/{programId}/observation-blocks");
        SubmitObservationBlocksRequest request = new(blocks);
        return client.PostAsJsonAsync(new Uri(path, UriKind.Relative), request, cancellationToken);
    }
    public static async Task<List<int>> SubmitForIdsAsync(
        this HttpClient client,
        int programId,
        IReadOnlyList<NewObservationBlock> blocks,
        CancellationToken cancellationToken
    )
    {
        HttpResponseMessage response = await client.SubmitAsync(programId, blocks, cancellationToken);
        response.EnsureSuccessStatusCode();
        SubmitObservationBlocksResponse? body = await response.Content.ReadFromJsonAsync<SubmitObservationBlocksResponse>(cancellationToken);
        return body!.Items.Select(i => i.Id).ToList();
    }
    public static Task<HttpResponseMessage> ChangeDependenciesAsync(
        this HttpClient client,
        int blockId,
        IReadOnlyList<int> predecessorIds,
        CancellationToken cancellationToken,
        int lagMinutes = 0
    )
    {
        string path = FormattableString.Invariant($"/api/observation-blocks/{blockId}/dependencies");
        ChangeDependenciesRequest request = new(predecessorIds.Select(id => new RequestedDependency(id, lagMinutes)).ToList());
        return client.PutAsJsonAsync(new Uri(path, UriKind.Relative), request, cancellationToken);
    }
    public static Task<HttpResponseMessage> WithdrawAsync(this HttpClient client, int blockId, CancellationToken cancellationToken)
    {
        Uri uri = new(FormattableString.Invariant($"/api/observation-blocks/{blockId}/withdraw"), UriKind.Relative);
        return client.PostAsync(uri, content: null, cancellationToken);
    }
    public static async Task<PageResponse<ObservationBlockResponse>> ListBlocksAsync(
        this HttpClient client,
        string query,
        CancellationToken cancellationToken
    )
    {
        Uri uri = new($"/api/observation-blocks?{query}", UriKind.Relative);
        PageResponse<ObservationBlockResponse>? page = await client.GetFromJsonAsync<PageResponse<ObservationBlockResponse>>(uri, cancellationToken);
        return page!;
    }
    public static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }
    public static string Join(this JsonElement array)
    {
        return string.Join(',', array.EnumerateArray().Select(e => e.GetString()));
    }
    public static string? Code(this JsonElement problem)
    {
        return problem.GetProperty("code").GetString();
    }
    public static string Errors(this JsonElement problem)
    {
        //Errors as "path=code" lines, in the order of the response.
        JsonElement.ArrayEnumerator items = problem.GetProperty("errors").EnumerateArray();
        IEnumerable<string> errors = items.Select(e => $"{e.GetProperty("path").GetString()}={e.GetProperty("code").GetString()}");
        return string.Join('\n', errors);
    }
}