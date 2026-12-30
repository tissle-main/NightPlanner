namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Site for which no draft was built.</summary>
/// <param name="SiteId">Skipped site.</param>
/// <param name="Code">Code of the reason.</param>
internal sealed record SkippedSiteResponse(int SiteId, string Code);