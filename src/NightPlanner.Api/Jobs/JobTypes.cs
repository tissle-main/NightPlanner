namespace NightPlanner.Api.Jobs;

internal static class JobTypes
{
    public const string WeatherUpdate = "weather-update";

    public static IReadOnlyList<string> All { get; } = [WeatherUpdate];
}