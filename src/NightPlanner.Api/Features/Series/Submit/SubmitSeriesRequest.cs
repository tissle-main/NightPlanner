namespace NightPlanner.Api.Features.Series.Submit;

/// <summary>Series to submit.</summary>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of each observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="Instances">Number of instances.</param>
/// <param name="PeriodNights">Nights between neighbouring instances.</param>
/// <param name="ToleranceNights">How many nights earlier or later than its middle night an instance can be observed.</param>
/// <param name="AnchorNight">Middle night of the first instance.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent, if limited.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees, if limited.</param>
internal sealed record SubmitSeriesRequest(
    int? TargetId,
    int? DurationMinutes,
    IReadOnlyList<string>? RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    int? Instances,
    int? PeriodNights,
    int? ToleranceNights,
    DateOnly? AnchorNight,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
);