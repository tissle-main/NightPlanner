namespace NightPlanner.Api.Jobs;

internal static class JobTypes
{
    public const string WeatherUpdate = "weather-update";
    public const string Forecast = "forecast";

    public static IReadOnlyList<string> All { get; } = [WeatherUpdate, Forecast];

    public static bool IsCancellable(string type)
    {
        //An accepted forecast of the weather must not be lost.
        return type != WeatherUpdate;
    }
}