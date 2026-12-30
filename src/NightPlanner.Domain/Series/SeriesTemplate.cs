namespace NightPlanner.Domain.Series;

/// <summary>Properties shared by all the instances of a series.</summary>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of each observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent; null when there is no limit.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees; null when there is no limit.</param>
public sealed record SeriesTemplate(
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
);