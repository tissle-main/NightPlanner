using Microsoft.AspNetCore.Mvc;

namespace NightPlanner.Api.Features.Availability;

internal sealed record AvailabilityQuery(
    [FromQuery(Name = "capabilities")] string[]? Capabilities,
    [FromQuery(Name = "minDuration")] int? MinDuration,
    [FromQuery(Name = "from")] DateTimeOffset? From,
    [FromQuery(Name = "to")] DateTimeOffset? To,
    [FromQuery(Name = "maxCloudCover")] decimal? MaxCloudCover,
    [FromQuery(Name = "maxSeeing")] decimal? MaxSeeing,
    [FromQuery(Name = "targetId")] int? TargetId,
    [FromQuery(Name = "limit")] int Limit = AvailabilityQuery.DefaultLimit
)
{
    #region Static
    public const int DefaultLimit = 50;
    public const int MaxLimit = 500;
    public const int MaxDurationMinutes = 1440;
    #endregion
}