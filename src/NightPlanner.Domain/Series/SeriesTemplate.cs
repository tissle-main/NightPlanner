namespace NightPlanner.Domain.Series;

public sealed record SeriesTemplate(
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
);