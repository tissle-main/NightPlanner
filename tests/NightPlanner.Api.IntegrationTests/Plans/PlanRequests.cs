using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.Plans;

internal static class PlanRequests
{
    private static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        //As text: the content can be read several times that way.
        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<JsonElement>(json);
    }
    public static async Task<HttpResponseMessage> PublishAsync(
        this HttpClient client,
        Guid planId,
        string? idempotencyKey,
        CancellationToken cancellationToken
    )
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri($"/api/plans/{planId}/publish", UriKind.Relative));
        if(idempotencyKey is not null)
        {
            request.Headers.Add(IdempotentRequest.HeaderName, idempotencyKey);
        }
        return await client.SendAsync(request, cancellationToken);
    }
    public static Task<HttpResponseMessage> ChangeAsync(this HttpClient client, Guid planId, object changes, CancellationToken cancellationToken)
    {
        return client.PatchAsJsonAsync(new Uri($"/api/plans/{planId}/assignments", UriKind.Relative), changes, cancellationToken);
    }
    public static async Task<string?> ReadCodeAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        return problem.TryGetProperty(DomainExceptionHandler.CodeExtension, out JsonElement code) ? code.GetString() : null;
    }
    public static async Task<string> ReadViolationsAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        IEnumerable<string> violations = problem.GetProperty(ProblemResults.ViolationsExtension).EnumerateArray().Select(
            v => $"{v.GetProperty("rule").GetString()}:{v.GetProperty("obId").GetInt32()}"
        );
        return string.Join(' ', violations);
    }
    public static async Task<ObservationBlock> LoadBlockAsync(this ApiFactory factory, int blockId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ObservationBlocks.AsNoTracking().SingleAsync(o => o.Id == blockId, cancellationToken);
    }
}