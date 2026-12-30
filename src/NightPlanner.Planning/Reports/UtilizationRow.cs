namespace NightPlanner.Planning.Reports;

/// <summary>Row of the utilization report.</summary>
/// <param name="SiteId">Site of the group; null when it covers several sites.</param>
/// <param name="TelescopeId">Telescope of the group; null when it covers several telescopes.</param>
/// <param name="WeekStart">Monday of the week; null when the rows are not grouped by week.</param>
/// <param name="NightMinutes">Total length of the nights, in minutes.</param>
/// <param name="ClosedMinutes">Time when the site was closed, in minutes.</param>
/// <param name="CompletedMinutes">Time of completed observations, in minutes.</param>
/// <param name="ScheduledMinutes">Time of observations that are still planned, in minutes.</param>
/// <param name="ArchivedMinutes">Time of imported observations, in minutes.</param>
public sealed record UtilizationRow(
    int? SiteId,
    int? TelescopeId,
    DateOnly? WeekStart,
    int NightMinutes,
    int ClosedMinutes,
    int CompletedMinutes,
    int ScheduledMinutes,
    int ArchivedMinutes
)
{
    /// <summary>Used part of the open time; null when the site was always closed.</summary>
    public decimal? Utilization
    {
        get
        {
            int openMinutes = NightMinutes - ClosedMinutes;
            return openMinutes == 0 ? null : (decimal)(CompletedMinutes + ScheduledMinutes + ArchivedMinutes) / openMinutes;
        }
    }
}