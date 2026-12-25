namespace NightPlanner.Planning.Reports;

public static class UtilizationReport
{
    private const int DaysPerWeek = 7;

    private static DateOnly WeekStartOf(DateOnly date)
    {
        int daysSinceMonday = (date.DayOfWeek - DayOfWeek.Monday + DaysPerWeek) % DaysPerWeek;
        return date.AddDays(-daysSinceMonday);
    }
    private static (int? SiteId, int? TelescopeId, DateOnly? WeekStart) KeyOf(TelescopeNight night, UtilizationGrouping grouping)
    {
        return grouping switch
        {
            UtilizationGrouping.Telescope => (night.SiteId, night.TelescopeId, null),
            UtilizationGrouping.Site => (night.SiteId, null, null),
            UtilizationGrouping.Week => (null, null, WeekStartOf(night.Date)),
            _ => throw new ArgumentOutOfRangeException(nameof(grouping), grouping, "Unknown grouping."),
        };
    }
    public static IReadOnlyList<UtilizationRow> Build(IEnumerable<TelescopeNight> nights, UtilizationGrouping grouping)
    {
        IEnumerable<UtilizationRow> rows = nights.GroupBy(n => KeyOf(n, grouping)).Select(
            g => new UtilizationRow(
                SiteId: g.Key.SiteId,
                TelescopeId: g.Key.TelescopeId,
                WeekStart: g.Key.WeekStart,
                NightMinutes: g.Sum(n => n.NightMinutes),
                ClosedMinutes: g.Sum(n => n.ClosedMinutes),
                CompletedMinutes: g.Sum(n => n.CompletedMinutes),
                ScheduledMinutes: g.Sum(n => n.ScheduledMinutes),
                ArchivedMinutes: g.Sum(n => n.ArchivedMinutes)
            )
        );
        return rows.OrderBy(r => r.WeekStart).ThenBy(r => r.SiteId).ThenBy(r => r.TelescopeId).ToList();
    }
}