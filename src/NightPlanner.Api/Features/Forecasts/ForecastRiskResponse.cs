namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastRiskResponse(int ObId, int ProgramId, DateTimeOffset? LatestStart, int? SeriesId, DateOnly? LastNight);