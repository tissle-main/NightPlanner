namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastPayload(DateOnly From, DateOnly To, bool Fairness, string Strategy);