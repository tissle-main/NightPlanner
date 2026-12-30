namespace NightPlanner.Planning.Reports;

/// <summary>Use of one telescope during one night.</summary>
/// <param name="SiteId">Site of the telescope.</param>
/// <param name="TelescopeId">Telescope.</param>
/// <param name="Date">Date of the night.</param>
/// <param name="NightMinutes">Length of the night, in minutes.</param>
/// <param name="ClosedMinutes">Time when the site was closed, in minutes.</param>
/// <param name="CompletedMinutes">Time of completed observations, in minutes.</param>
/// <param name="ScheduledMinutes">Time of observations that are still planned, in minutes.</param>
/// <param name="ArchivedMinutes">Time of imported observations, in minutes.</param>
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