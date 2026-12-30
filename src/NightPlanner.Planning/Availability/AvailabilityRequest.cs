namespace NightPlanner.Planning.Availability;

/// <summary>What free time to look for.</summary>
/// <param name="From">Start of the searched period, UTC.</param>
/// <param name="To">End of the searched period, UTC, exclusive.</param>
/// <param name="MinDurationMinutes">Shortest useful interval, in minutes.</param>
/// <param name="RequiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent; null when any is acceptable.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds; null when any is acceptable.</param>
/// <param name="TargetId">Target that must be visible; null when it does not matter.</param>
public sealed record AvailabilityRequest(
    DateTimeOffset From,
    DateTimeOffset To,
    int MinDurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    int? TargetId
);