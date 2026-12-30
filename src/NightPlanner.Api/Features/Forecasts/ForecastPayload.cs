namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Parameters of a forecast job.</summary>
/// <param name="From">First night.</param>
/// <param name="To">Last night, inclusive.</param>
/// <param name="Fairness">Whether programs that lag behind their share get a bonus.</param>
/// <param name="Strategy">Name of the planning strategy.</param>
internal sealed record ForecastPayload(DateOnly From, DateOnly To, bool Fairness, string Strategy);