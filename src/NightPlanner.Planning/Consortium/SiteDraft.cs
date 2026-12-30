namespace NightPlanner.Planning.Consortium;

/// <summary>Finished draft of one site.</summary>
/// <param name="SiteId">Site of the draft.</param>
/// <param name="Draft">Draft of its plan.</param>
public sealed record SiteDraft(int SiteId, NightPlanDraft Draft);