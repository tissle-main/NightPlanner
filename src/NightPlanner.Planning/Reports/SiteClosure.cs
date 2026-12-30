using NightPlanner.Domain.Common;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Planning.Reports;

/// <summary>Counts the time when a site cannot observe.</summary>
public static class SiteClosure
{
    /// <summary>Returns how long the site is closed during the night, in minutes; time without a forecast counts as closed.</summary>
    /// <param name="night">Time of the night.</param>
    /// <param name="forecast">Weather forecast of the site.</param>
    /// <returns>The closed time, in minutes.</returns>
    public static int MinutesOf(TimeInterval night, IEnumerable<WeatherForecastHour> forecast)
    {
        //Counting the open time makes the time without a forecast closed.
        return night.DurationMinutes - forecast.Where(h => !h.IsSiteClosed).Sum(OpenMinutes);

        int OpenMinutes(WeatherForecastHour hour)
        {
            DateTimeOffset start = hour.Start > night.Start ? hour.Start : night.Start;
            DateTimeOffset end = hour.End < night.End ? hour.End : night.End;
            return Math.Max(0, (int)(end - start).TotalMinutes);
        }
    }
}