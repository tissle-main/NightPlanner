namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal sealed record NewObservationBlock(
    string? ClientKey,
    int? TargetId,
    int? DurationMinutes,
    IReadOnlyList<string>? RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    DateTimeOffset? EarliestStart,
    DateTimeOffset? LatestStart,
    IReadOnlyList<NewDependency>? Dependencies,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
);