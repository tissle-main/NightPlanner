namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Drafts of all the sites in a response.</summary>
/// <param name="Night">Date of the night.</param>
/// <param name="Strategy">Strategy that built the drafts.</param>
/// <param name="PlanValue">Total value of the drafts.</param>
/// <param name="ElapsedMs">Time of the calculation, in milliseconds.</param>
/// <param name="Plans">Drafts.</param>
/// <param name="Skipped">Sites without a draft.</param>
internal sealed record NightDraftsResponse(
    DateOnly Night,
    string Strategy,
    decimal PlanValue,
    long ElapsedMs,
    IReadOnlyList<PlanResponse> Plans,
    IReadOnlyList<SkippedSiteResponse> Skipped
);