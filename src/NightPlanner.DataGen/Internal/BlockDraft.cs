namespace NightPlanner.DataGen.Internal;

/// <summary>Properties of a block before it gets an identifier and a quota.</summary>
/// <param name="ProgramIndex">Zero-based index of the program.</param>
/// <param name="TargetId">Target to observe.</param>
/// <param name="DurationMinutes">Duration of the observation, in minutes.</param>
/// <param name="Capabilities">Required capabilities.</param>
/// <param name="MaxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="MaxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="EarliestStart">Earliest allowed start, if limited.</param>
/// <param name="LatestStart">Latest allowed start, if limited.</param>
/// <param name="SubmittedAt">Moment of submission.</param>
/// <param name="MaxMoonIllumination">Highest acceptable illumination of the Moon, in percent, if limited.</param>
/// <param name="MinMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees, if limited.</param>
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