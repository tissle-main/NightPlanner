namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

internal sealed record NightDraftsOutcome(TimeSpan Elapsed, IReadOnlyList<BuiltSiteDraft> Drafts, IReadOnlyList<SkippedSiteResponse> Skipped);