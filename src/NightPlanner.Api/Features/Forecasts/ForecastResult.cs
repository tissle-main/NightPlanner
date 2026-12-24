namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastResult(
    DateOnly From,
    DateOnly To,
    bool Fairness,
    string Strategy,
    decimal PlanValue,
    decimal MaxShareDeviation,
    IReadOnlyList<ForecastProgramResponse> Programs,
    IReadOnlyList<ForecastRiskResponse> AtRisk,
    IReadOnlyList<ForecastNightResponse> Nights
);