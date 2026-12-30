using Microsoft.AspNetCore.Mvc;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Parameters of the utilization report.</summary>
/// <param name="From">First night.</param>
/// <param name="To">End of the period, exclusive.</param>
/// <param name="GroupBy">How to group the rows.</param>
internal sealed record TelescopeUtilizationQuery(
    [FromQuery(Name = "from")] DateOnly? From,
    [FromQuery(Name = "to")] DateOnly? To,
    [FromQuery(Name = "groupBy")] string GroupBy = nameof(UtilizationGrouping.Telescope)
)
{
    #region Static
    /// <summary>Longest period, in days.</summary>
    public const int MaxPeriodDays = 366;
    #endregion
}