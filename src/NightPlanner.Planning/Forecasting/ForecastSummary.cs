namespace NightPlanner.Planning.Forecasting;

/// <summary>Totals of a forecast.</summary>
/// <param name="PlanValue">Total value of all the nights.</param>
/// <param name="MaxShareDeviation">Largest difference between the target and actual shares of a program.</param>
/// <param name="Programs">Forecast for each program.</param>
/// <param name="AtRisk">Blocks that will probably not be observed in time.</param>
public sealed record ForecastSummary(
    decimal PlanValue,
    decimal MaxShareDeviation,
    IReadOnlyList<ProgramForecast> Programs,
    IReadOnlyList<BlockAtRisk> AtRisk
);