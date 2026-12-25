namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

internal sealed record NightDraftsResponse(
    DateOnly Night,
    string Strategy,
    decimal PlanValue,
    long ElapsedMs,
    IReadOnlyList<PlanResponse> Plans,
    IReadOnlyList<SkippedSiteResponse> Skipped
);