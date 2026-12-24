using System.Globalization;
using System.Net.Http.Json;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.IntegrationTests.Plans;

internal static class PlanVersionRequests
{
    public static async Task<Guid> PublishDraftAsync(this HttpClient client, PlanScenario scenario, CancellationToken cancellationToken)
    {
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        using HttpResponseMessage response = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return draft.PlanId;
    }
    public static async Task<PageResponse<PlanVersionResponse>> ListVersionsAsync(
        this HttpClient client,
        Guid planId,
        CancellationToken cancellationToken,
        string query = ""
    )
    {
        Uri uri = new($"/api/plans/{planId}/versions{query}", UriKind.Relative);
        PageResponse<PlanVersionResponse>? page = await client.GetFromJsonAsync<PageResponse<PlanVersionResponse>>(uri, cancellationToken);
        return page!;
    }
    public static async Task<PlanVersionResponse> LatestVersionAsync(this HttpClient client, Guid planId, CancellationToken cancellationToken)
    {
        return (await client.ListVersionsAsync(planId, cancellationToken)).Items[0];
    }
    public static Task<HttpResponseMessage> RollBackAsync(this HttpClient client, Guid planId, int number, CancellationToken cancellationToken)
    {
        Uri uri = new(FormattableString.Invariant($"/api/plans/{planId}/versions/{number}/rollback"), UriKind.Relative);
        return client.PostAsync(uri, content: null, cancellationToken);
    }
    public static async Task<bool> IsLatestVersionCurrentAsync(
        this HttpClient client,
        PlanScenario scenario,
        Guid planId,
        CancellationToken cancellationToken
    )
    {
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        Uri uri = new(FormattableString.Invariant($"/api/plans/{planId}/versions/{plan!.Version}"), UriKind.Relative);
        PlanVersionDetailsResponse? version = await client.GetFromJsonAsync<PlanVersionDetailsResponse>(uri, cancellationToken);
        IEnumerable<VersionAssignmentResponse> current = plan.Assignments.Select(
            a => new VersionAssignmentResponse(a.ObId, a.TelescopeId, a.InstrumentId, a.Start, a.End)
        );
        return current.SequenceEqual(version!.Assignments);
    }
    public static string Describe(this PlanVersionResponse version)
    {
        return FormattableString.Invariant($"{version.Number} {version.Cause} {version.Author ?? "-"}: {version.Changes.Describe()}");
    }
    public static string Describe(this PlanDiffResponse diff)
    {
        IEnumerable<string> added = diff.Added.Select(a => $"+{Place(a)}");
        IEnumerable<string> removed = diff.Removed.Select(a => $"-{Place(a)}");
        IEnumerable<string> moved = diff.Moved.Select(m => string.Create(CultureInfo.InvariantCulture, $"~{Place(m.From)}>{m.To.Start:HH:mm}"));
        return string.Join(' ', [..added, ..removed, ..moved, string.Create(CultureInfo.InvariantCulture, $"={diff.Unchanged}")]);

        static string Place(VersionAssignmentResponse assignment)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{assignment.ObId}@{assignment.Start:HH:mm}");
        }
    }
}