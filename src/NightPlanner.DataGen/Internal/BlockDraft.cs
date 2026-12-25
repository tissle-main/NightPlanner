namespace NightPlanner.DataGen.Internal;

internal sealed record BlockDraft(
    int ProgramIndex,
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> Capabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    DateTimeOffset? EarliestStart,
    DateTimeOffset? LatestStart,
    DateTimeOffset SubmittedAt,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
);