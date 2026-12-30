namespace NightPlanner.Planning.Reports;

/// <summary>Report on how much of the available time the telescopes are used.</summary>
public static class UtilizationReport
{
    /// <summary>Number of days in a week.</summary>
    private const int DaysPerWeek = 7;

    /// <summary>Returns the Monday of the week.</summary>
    /// <param name="date">Any day of the week.</param>
    /// <returns>The Monday of the week.</returns>
    private static DateOnly WeekStartOf(DateOnly date)
    {
        int daysSinceMonday = (date.DayOfWeek - DayOfWeek.Monday + DaysPerWeek) % DaysPerWeek;
        return date.AddDays(-daysSinceMonday);
    }

    /// <summary>Returns the group a night belongs to.</summary>
    /// <param name="night">Use of a telescope during the night.</param>
    /// <param name="grouping">How to group the nights.</param>
    /// <returns>The group a night belongs to.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The grouping is unknown.</exception>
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

    /// <summary>Sums up the nights by group.</summary>
    /// <param name="nights">Use of the telescopes by night.</param>
    /// <param name="grouping">How to group the nights.</param>
    /// <returns>The rows of the report.</returns>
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