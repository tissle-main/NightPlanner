namespace NightPlanner.Planning.Availability;

public sealed record AvailabilityRequest(
    DateTimeOffset From,
    DateTimeOffset To,
    int MinDurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    int? TargetId
);