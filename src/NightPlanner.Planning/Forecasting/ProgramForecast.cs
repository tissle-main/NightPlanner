namespace NightPlanner.Planning.Forecasting;

public sealed record ProgramForecast(
    int ProgramId,
    int PublishedMinutes,
    int PlannedMinutes,
    int PendingDemandMinutes,
    decimal? CompletionPercent,
    decimal? TargetShare,
    decimal? ActualShare
);