namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Block that will probably not be observed in time.</summary>
/// <param name="ObId">Block at risk.</param>
/// <param name="ProgramId">Program of the block.</param>
/// <param name="LatestStart">Latest allowed start; null when it is not limited.</param>
/// <param name="SeriesId">Series of the block; null for a separate block.</param>
/// <param name="LastNight">Last night of a series instance; null for a separate block.</param>
internal sealed record ForecastRiskResponse(int ObId, int ProgramId, DateTimeOffset? LatestStart, int? SeriesId, DateOnly? LastNight);