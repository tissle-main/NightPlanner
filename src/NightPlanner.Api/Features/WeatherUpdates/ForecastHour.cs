namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record ForecastHour(DateTimeOffset? Start, decimal? CloudCover, decimal? Seeing, decimal? Humidity, decimal? WindSpeed);