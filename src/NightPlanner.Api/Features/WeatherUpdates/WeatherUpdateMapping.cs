using System.Text.Json;
using NightPlanner.Api.Jobs;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Features.WeatherUpdates;

internal static class WeatherUpdateMapping
{
    public static WeatherForecastHour ToForecast(this ForecastHour hour, int siteId)
    {
        return new WeatherForecastHour(
            siteId: siteId,
            start: hour.Start!.Value,
            cloudCover: hour.CloudCover!.Value,
            seeing: hour.Seeing!.Value,
            humidity: hour.Humidity!.Value,
            windSpeed: hour.WindSpeed!.Value
        );
    }
    public static WeatherUpdatePayload ReadPayload(this BackgroundJob job)
    {
        return JsonSerializer.Deserialize<WeatherUpdatePayload>(job.Payload, JsonSerializerOptions.Web)!;
    }
    public static WeatherUpdateResponse ToResponse(this BackgroundJob job)
    {
        return new WeatherUpdateResponse(
            UpdateId: job.Id,
            SiteId: job.ReadPayload().SiteId,
            Status: job.Status.ToString(),
            Attempts: job.Attempts,
            ReceivedAt: job.CreatedAt,
            StartedAt: job.StartedAt,
            FinishedAt: job.FinishedAt,
            Error: job.ErrorCode is null ? null : new WeatherUpdateError(job.ErrorCode, job.ErrorMessage!),
            Result: job.Result is null ? null : JsonSerializer.Deserialize<WeatherUpdateResult>(job.Result, JsonSerializerOptions.Web)
        );
    }
}