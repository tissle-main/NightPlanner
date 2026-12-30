namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Weather forecast for one hour.</summary>
/// <param name="Start">Start of the hour, UTC.</param>
/// <param name="CloudCover">Cloud cover, in percent.</param>
/// <param name="Seeing">Atmospheric seeing, in arcseconds.</param>
/// <param name="Humidity">Relative humidity, in percent.</param>
/// <param name="WindSpeed">Wind speed.</param>
internal sealed record ForecastHour(DateTimeOffset? Start, decimal? CloudCover, decimal? Seeing, decimal? Humidity, decimal? WindSpeed);