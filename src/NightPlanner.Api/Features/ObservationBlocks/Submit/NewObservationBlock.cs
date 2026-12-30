namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Block to submit.</summary>
/// <param name="ClientKey">Name of the block within the batch, used by dependencies.</param>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of the observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="EarliestStart">Earliest allowed start, if limited.</param>
/// <param name="LatestStart">Latest allowed start, if limited.</param>
/// <param name="Dependencies">Predecessors of the block.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent, if limited.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees, if limited.</param>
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