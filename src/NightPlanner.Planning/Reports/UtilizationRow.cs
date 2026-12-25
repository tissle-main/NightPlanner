namespace NightPlanner.Planning.Reports;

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
    public decimal? Utilization
    {
        get
        {
            int openMinutes = NightMinutes - ClosedMinutes;
            return openMinutes == 0 ? null : (decimal)(CompletedMinutes + ScheduledMinutes + ArchivedMinutes) / openMinutes;
        }
    }
}