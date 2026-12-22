using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

internal static class WeatherGenerator
{
    private const int PartlyClosedNight = 2;
    private const int FullyClosedNight = 5;

    private static DateTimeOffset HourOf(DateTimeOffset time)
    {
        return new DateTimeOffset(time.Year, time.Month, time.Day, time.Hour, 0, 0, TimeSpan.Zero);
    }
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