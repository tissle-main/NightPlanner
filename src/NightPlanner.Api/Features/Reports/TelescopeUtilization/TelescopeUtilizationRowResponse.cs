namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

internal sealed record TelescopeUtilizationRowResponse(
    int? SiteId,
    int? TelescopeId,
    DateOnly? WeekStart,
    int NightMinutes,
    int ClosedMinutes,
    int CompletedMinutes,
    int ScheduledMinutes,
    int ArchivedMinutes,
    decimal? Utilization
);