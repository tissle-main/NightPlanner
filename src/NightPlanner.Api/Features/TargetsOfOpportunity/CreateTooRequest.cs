namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Target of opportunity to observe.</summary>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of the observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="WindowStart">Earliest start of the observation, UTC.</param>
/// <param name="Deadline">Moment by which the observation has to end, UTC.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent, if limited.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees, if limited.</param>
internal sealed record CreateTooRequest(
    int? TargetId,
    int? DurationMinutes,
    IReadOnlyList<string>? RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    DateTimeOffset? WindowStart,
    DateTimeOffset? Deadline,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
)
{
    #region Static
    /// <summary>Longest window, in days.</summary>
    public const int MaxWindowDays = 7;
    #endregion
}