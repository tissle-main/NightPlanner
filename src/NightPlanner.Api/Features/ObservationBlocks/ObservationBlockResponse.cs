using System.Text.Json.Serialization;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Observation block in a response.</summary>
/// <param name="Id">Identifier of the block.</param>
/// <param name="ProgramId">Program of the block; null for a target of opportunity.</param>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of the observation, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent; null when there is no limit.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees; null when there is no limit.</param>
/// <param name="EarliestStart">Earliest allowed start; null when it is not limited.</param>
/// <param name="LatestStart">Latest allowed start; null when it is not limited.</param>
/// <param name="SeriesId">Series of the block; null for a separate block.</param>
/// <param name="FirstNight">First night of a series instance.</param>
/// <param name="LastNight">Last night of a series instance.</param>
/// <param name="TimeCritical">Whether the block can only be observed at a certain time or on certain nights.</param>
/// <param name="IsToo">Whether the block is a target of opportunity.</param>
/// <param name="Status">Current status.</param>
/// <param name="LastReturnReason">Why the block last left a plan.</param>
/// <param name="FailedAttempts">Number of failed attempts.</param>
/// <param name="SubmittedAt">Moment of submission.</param>
/// <param name="StartedAt">Actual start; null when the observation has not started.</param>
/// <param name="CompletedAt">Actual end; null when the observation is not completed.</param>
/// <param name="Dependencies">Predecessors with their lags.</param>
internal sealed record ObservationBlockResponse(
    int Id,
    int? ProgramId,
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    decimal? MaxMoonIllumination,
    double? MinMoonDistanceDeg,
    DateTimeOffset? EarliestStart,
    DateTimeOffset? LatestStart,
    int? SeriesId,
    DateOnly? FirstNight,
    DateOnly? LastNight,
    bool TimeCritical,
    bool IsToo,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ObservationBlockStatus>))] ObservationBlockStatus Status,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ReturnReason>))] ReturnReason? LastReturnReason,
    int FailedAttempts,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<DependencyResponse> Dependencies
);