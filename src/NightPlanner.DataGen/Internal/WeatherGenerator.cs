using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates weather forecasts.</summary>
internal static class WeatherGenerator
{
    /// <summary>Number of the night that always has closed hours.</summary>
    private const int PartlyClosedNight = 2;

    /// <summary>Number of the night that is always closed completely.</summary>
    private const int FullyClosedNight = 5;

    /// <summary>Returns the start of the hour that contains the moment.</summary>
    /// <param name="time">Moment to convert, UTC.</param>
    /// <returns>The start of the hour that contains the moment.</returns>
    private static DateTimeOffset HourOf(DateTimeOffset time)
    {
        return new DateTimeOffset(time.Year, time.Month, time.Day, time.Hour, 0, 0, TimeSpan.Zero);
    }

    /// <summary>Adds an hourly forecast to every night.</summary>
    /// <param name="schedule">Generated nights.</param>
    /// <param name="seed">Number that determines the generated values.</param>
    public static void Generate(NightSchedule schedule, ulong seed)
    {
        DataRandom random = new(seed, "weather");
        foreach(NightContext context in schedule.Nights)
        {
            List<DateTimeOffset> hours = [];
            for(DateTimeOffset hour = HourOf(context.Night.Start); hour < context.Night.End; hour = hour.AddHours(1))
            {
                hours.Add(hour);
            }

            bool fullyClosed = context.Index == FullyClosedNight || random.Chance(3);
            bool partlyClosed = context.Index == PartlyClosedNight || random.Chance(8);
            int closureStart = random.Next(hours.Count);
            int closureEnd = closureStart + random.Between(2, 4);
            bool windy = random.Chance(50);
            int cloud = random.Between(0, 60);
            int seeing = random.Between(70, 160);

            for(int i = 0; i < hours.Count; i++)
            {
                bool closed = fullyClosed || (partlyClosed && i >= closureStart && i < closureEnd);
                cloud = Math.Clamp(cloud + random.Between(-10, 10), 0, 100);
                seeing = Math.Clamp(seeing + random.Between(-15, 15), 60, 250);
                bool humid = closed && !windy;
                bool stormy = closed && windy;
                context.Weather.Add(new WeatherForecastHour(
                    siteId: context.Night.SiteId,
                    start: hours[i],
                    cloudCover: cloud,
                    seeing: seeing / 100m,
                    humidity: humid ? random.Between(86, 99) : random.Between(20, 80),
                    windSpeed: stormy ? random.Between(16, 28) : random.Between(0, 12)
                ));
            }
        }
    }
}