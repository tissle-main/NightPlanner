using System.Text.Json.Serialization;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks;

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