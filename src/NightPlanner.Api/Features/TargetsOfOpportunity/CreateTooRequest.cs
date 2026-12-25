namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal sealed record CreateTooRequest(
    int? TargetId,
    int? DurationMinutes,
    IReadOnlyList<string>? RequiredCapabilities,
    decimal? MaxCloudCover,
    decimal? MaxSeeing,
    DateTimeOffset? WindowStart,
    DateTimeOffset? Deadline,
    decimal? MaxMoonIllumination = null,
    double? MinMoonDistanceDeg = null
)
{
    #region Static
    public const int MaxWindowDays = 7;
    #endregion
}