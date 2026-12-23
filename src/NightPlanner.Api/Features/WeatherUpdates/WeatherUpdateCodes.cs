namespace NightPlanner.Api.Features.WeatherUpdates;

internal static class WeatherUpdateCodes
{
    public const string NotFound = "weather_update_not_found";
    public const string IdReused = "weather_update_id_reused";
    public const string HoursSizeInvalid = "weather_update_hours_size_invalid";
    public const string HourDuplicate = "weather_update_hour_duplicate";
}