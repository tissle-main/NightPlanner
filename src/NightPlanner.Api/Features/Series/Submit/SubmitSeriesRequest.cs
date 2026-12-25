namespace NightPlanner.Api.Features.Series.Submit;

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