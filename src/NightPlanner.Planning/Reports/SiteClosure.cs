using NightPlanner.Domain.Common;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Planning.Reports;

public static class SiteClosure
{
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