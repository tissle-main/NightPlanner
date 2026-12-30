namespace NightPlanner.Web.Models;

/// <summary>Site as returned by the API.</summary>
/// <param name="Id">Identifier of the site.</param>
/// <param name="Name">Name of the site.</param>
/// <param name="TimeZoneId">Time zone of the site.</param>
public sealed record SiteResponse(int Id, string Name, string TimeZoneId);