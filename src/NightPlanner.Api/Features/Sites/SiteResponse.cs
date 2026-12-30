namespace NightPlanner.Api.Features.Sites;

/// <summary>Site in a response.</summary>
/// <param name="Id">Identifier of the site.</param>
/// <param name="Name">Name of the site.</param>
/// <param name="TimeZoneId">Time zone of the site.</param>
internal sealed record SiteResponse(int Id, string Name, string TimeZoneId);