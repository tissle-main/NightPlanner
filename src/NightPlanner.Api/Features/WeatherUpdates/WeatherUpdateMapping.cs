using System.Text.Json;
using NightPlanner.Api.Jobs;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Conversions for weather updates.</summary>
internal static class WeatherUpdateMapping
{
    /// <summary>Converts a complete hour to a domain object, which checks the values.</summary>
    /// <param name="hour">Hour to convert.</param>
    /// <param name="siteId">Identifier of the site.</param>
    /// <returns>The checked forecast for the hour.</returns>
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

    /// <summary>Reads the update from the job.</summary>
    /// <param name="job">Job of the update.</param>
    /// <returns>The update as it was submitted.</returns>
    public static WeatherUpdatePayload ReadPayload(this BackgroundJob job)
    {
        return JsonSerializer.Deserialize<WeatherUpdatePayload>(job.Payload, JsonSerializerOptions.Web)!;
    }

    /// <summary>Converts the job to a response.</summary>
    /// <param name="job">Job of the update.</param>
    /// <returns>The converted response.</returns>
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