namespace NightPlanner.Planning.Reports;

public sealed record TelescopeNight(
    int SiteId,
    int TelescopeId,
    DateOnly Date,
    int NightMinutes,
    int ClosedMinutes,
    int CompletedMinutes,
    int ScheduledMinutes,
    int ArchivedMinutes
);