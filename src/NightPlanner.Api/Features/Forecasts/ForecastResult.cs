namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Result of a forecast job.</summary>
/// <param name="From">First night.</param>
/// <param name="To">Last night, inclusive.</param>
/// <param name="Fairness">Whether programs that lag behind their share got a bonus.</param>
/// <param name="Strategy">Name of the planning strategy.</param>
/// <param name="PlanValue">Total value of all the nights.</param>
/// <param name="MaxShareDeviation">Largest difference between the target and actual shares of a program.</param>
/// <param name="Programs">Forecast for each program.</param>
/// <param name="AtRisk">Blocks that will probably not be observed in time.</param>
/// <param name="Nights">Simulated nights.</param>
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