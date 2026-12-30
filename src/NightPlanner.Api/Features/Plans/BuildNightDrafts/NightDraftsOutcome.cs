namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Result of planning one night for all the sites.</summary>
/// <param name="Elapsed">Time of the calculation.</param>
/// <param name="Drafts">Saved drafts.</param>
/// <param name="Skipped">Sites without a draft.</param>
internal sealed record NightDraftsOutcome(TimeSpan Elapsed, IReadOnlyList<BuiltSiteDraft> Drafts, IReadOnlyList<SkippedSiteResponse> Skipped);