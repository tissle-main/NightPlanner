namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Forecast for a program.</summary>
/// <param name="ProgramId">Identifier of the program.</param>
/// <param name="PublishedMinutes">Minutes in the published plans.</param>
/// <param name="PlannedMinutes">Minutes added by the forecast.</param>
/// <param name="PendingDemandMinutes">Minutes of all the blocks that waited to be planned.</param>
/// <param name="CompletionPercent">Part of the waiting minutes that gets planned, in percent; null when nothing waited.</param>
/// <param name="TargetShare">Share of time that follows from the quota; null when the program does not compete.</param>
/// <param name="ActualShare">Share of time in the forecast; null when the program does not compete.</param>
internal sealed record ForecastProgramResponse(
    int ProgramId,
    int PublishedMinutes,
    int PlannedMinutes,
    int PendingDemandMinutes,
    decimal? CompletionPercent,
    decimal? TargetShare,
    decimal? ActualShare
);