namespace NightPlanner.Api.Jobs;

internal static class JobTypes
{
    public const string WeatherUpdate = "weather-update";
    public const string Forecast = "forecast";
    public const string ScheduleImport = "schedule-import";

    public static IReadOnlyList<string> All { get; } = [WeatherUpdate, Forecast, ScheduleImport];

    public static bool IsCancellable(string type)
    {
        //An accepted forecast of the weather must not be lost.
        return type != WeatherUpdate;
    }
    public static bool IsRestartedAfterInterruption(string type)
    {
        //An interrupted import fails, so that the user decides whether to send the file again.
        return type != ScheduleImport;
    }
}