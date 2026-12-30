using Microsoft.AspNetCore.Mvc;

namespace NightPlanner.Api.Features.Availability;

/// <summary>Parameters of the search for free time.</summary>
/// <param name="Capabilities">Capabilities that a single instrument must have.</param>
/// <param name="MinDuration">Shortest useful interval, in minutes.</param>
/// <param name="From">Start of the searched period.</param>
/// <param name="To">End of the searched period, exclusive.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="TargetId">Target that must be visible.</param>
/// <param name="Limit">Largest number of results.</param>
internal sealed record AvailabilityQuery(
    [FromQuery(Name = "capabilities")] string[]? Capabilities,
    [FromQuery(Name = "minDuration")] int? MinDuration,
    [FromQuery(Name = "from")] DateTimeOffset? From,
    [FromQuery(Name = "to")] DateTimeOffset? To,
    [FromQuery(Name = "maxCloudCover")] decimal? MaxCloudCover,
    [FromQuery(Name = "maxSeeing")] decimal? MaxSeeing,
    [FromQuery(Name = "targetId")] int? TargetId,
    [FromQuery(Name = "limit")] int Limit = AvailabilityQuery.DefaultLimit
)
{
    #region Static
    /// <summary>Number of results when none is given.</summary>
    public const int DefaultLimit = 50;

    /// <summary>Largest number of results that can be requested.</summary>
    public const int MaxLimit = 500;

    /// <summary>Longest duration that can be requested, in minutes.</summary>
    public const int MaxDurationMinutes = 1440;
    #endregion
}