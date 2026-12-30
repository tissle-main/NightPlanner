namespace NightPlanner.Api.Features.MoonData;

/// <summary>Result of storing Moon data.</summary>
/// <param name="SiteId">Site of the data.</param>
/// <param name="Added">Number of new hours.</param>
/// <param name="Replaced">Number of hours whose data was replaced.</param>
internal sealed record MoonDataResponse(int SiteId, int Added, int Replaced);