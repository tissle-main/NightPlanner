namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastProgramResponse(
    int ProgramId,
    int PublishedMinutes,
    int PlannedMinutes,
    int PendingDemandMinutes,
    decimal? CompletionPercent,
    decimal? TargetShare,
    decimal? ActualShare
);