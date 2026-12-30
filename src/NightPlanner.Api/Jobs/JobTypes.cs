namespace NightPlanner.Api.Jobs;

/// <summary>Types of background jobs.</summary>
internal static class JobTypes
{
    /// <summary>Processes a new weather forecast.</summary>
    public const string WeatherUpdate = "weather-update";

    /// <summary>Forecasts the planning of many nights.</summary>
    public const string Forecast = "forecast";

    /// <summary>Imports past observations.</summary>
    public const string ScheduleImport = "schedule-import";

    /// <summary>All the types.</summary>
    public static IReadOnlyList<string> All { get; } = [WeatherUpdate, Forecast, ScheduleImport];

    /// <summary>Tells whether a user can cancel jobs of the type.</summary>
    /// <param name="type">Type to check.</param>
    /// <returns><c>true</c> if a user can cancel jobs of the type; otherwise, <c>false</c>.</returns>
    public static bool IsCancellable(string type)
    {
        //An accepted forecast of the weather must not be lost.
        return type != WeatherUpdate;
    }

    /// <summary>Tells whether a job of the type continues after the service was stopped.</summary>
    /// <param name="type">Type to check.</param>
    /// <returns><c>true</c> if a job of the type continues after the service was stopped; otherwise, <c>false</c>.</returns>
    public static bool IsRestartedAfterInterruption(string type)
    {
        //An interrupted import fails, so that the user decides whether to send the file again.
        return type != ScheduleImport;
    }
}