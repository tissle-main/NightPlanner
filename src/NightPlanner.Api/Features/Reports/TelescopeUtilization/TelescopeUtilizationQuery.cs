using Microsoft.AspNetCore.Mvc;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

internal sealed record TelescopeUtilizationQuery(
    [FromQuery(Name = "from")] DateOnly? From,
    [FromQuery(Name = "to")] DateOnly? To,
    [FromQuery(Name = "groupBy")] string GroupBy = nameof(UtilizationGrouping.Telescope)
)
{
    #region Static
    public const int MaxPeriodDays = 366;
    #endregion
}