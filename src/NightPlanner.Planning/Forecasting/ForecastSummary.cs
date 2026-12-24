namespace NightPlanner.Planning.Forecasting;

public sealed record ForecastSummary(
    decimal PlanValue,
    decimal MaxShareDeviation,
    IReadOnlyList<ProgramForecast> Programs,
    IReadOnlyList<BlockAtRisk> AtRisk
);