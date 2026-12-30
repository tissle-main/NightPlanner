using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Planning.Snapshots;

/// <summary>Observation block as the planning sees it.</summary>
/// <param name="Id">Identifier of the block.</param>
/// <param name="ProgramId">Program of the block; null for a target of opportunity.</param>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of the observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="EarliestStart">Earliest allowed start; null when it is not limited.</param>
/// <param name="LatestStart">Latest allowed start; null when it is not limited.</param>
/// <param name="SubmittedOn">Date from which the waiting is counted.</param>
/// <param name="Status">Status at the moment of the snapshot.</param>
/// <param name="Dependencies">Predecessors with their lags.</param>
public sealed record PlanningBlock(
    int Id,
    int? ProgramId,
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    DateTimeOffset? EarliestStart,
    DateTimeOffset? LatestStart,
    DateOnly SubmittedOn,
    ObservationBlockStatus Status,
    IReadOnlyList<PlanningDependency> Dependencies
)
{
    /// <summary>Series of the block; null for a separate block.</summary>
    public int? SeriesId { get; init; }

    /// <summary>Nights on which a series instance can be observed; null for a separate block.</summary>
    public NightRange? Nights { get; init; }

    /// <summary>Highest acceptable illumination of the Moon, in percent; null when there is no limit.</summary>
    public decimal? MaxMoonIllumination { get; init; }

    /// <summary>Smallest acceptable distance to the Moon, in degrees; null when there is no limit.</summary>
    public double? MinMoonDistanceDeg { get; init; }

    /// <summary>Whether the block can only be observed at a certain time or on certain nights.</summary>
    public bool IsTimeCritical
    {
        get => EarliestStart is not null || Nights is not null;
    }

    /// <summary>Whether the block has any limit that concerns the Moon.</summary>
    public bool HasMoonLimits
    {
        get => MaxMoonIllumination is not null || MinMoonDistanceDeg is not null;
    }

    /// <summary>Whether the block is an urgent observation without a program.</summary>
    public bool IsTargetOfOpportunity
    {
        get => ProgramId is null;
    }
}