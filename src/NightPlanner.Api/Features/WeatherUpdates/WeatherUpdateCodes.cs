namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Error codes of weather updates.</summary>
internal static class WeatherUpdateCodes
{
    /// <summary>The update does not exist.</summary>
    public const string NotFound = "weather_update_not_found";

    /// <summary>The identifier was already used for another update.</summary>
    public const string IdReused = "weather_update_id_reused";

    /// <summary>The number of hours is out of range.</summary>
    public const string HoursSizeInvalid = "weather_update_hours_size_invalid";

    /// <summary>The same hour occurs more than once.</summary>
    public const string HourDuplicate = "weather_update_hour_duplicate";
}