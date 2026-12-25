using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

internal static class MoonGenerator
{
    private const double SynodicMonthDays = 29.530588;
    private const double YearDays = 365.2422;
    private const double FullCircleDeg = 360d;
    private const double DegreesPerHour = 15d;
    private const double ObliquityDeg = 23.4;

    private static readonly DateTimeOffset NewMoon = new(2000, 1, 6, 18, 14, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Equinox = new(2000, 3, 20, 7, 35, 0, TimeSpan.Zero);

    private static double Normalize(double degrees)
    {
        double angle = Math.Round(degrees % FullCircleDeg, 2);
        double positive = angle < 0 ? angle + FullCircleDeg : angle;
        return positive >= FullCircleDeg ? 0d : positive;
    }
    private static MoonHour HourOf(NightContext context, int latitude, DateTimeOffset hour)
    {
        //A plausible Moon, not an ephemeris: a circular orbit along the ecliptic, with the middle of the night taken as local midnight.
        double sun = (hour - Equinox).TotalDays / YearDays * FullCircleDeg;
        double elongation = (hour - NewMoon).TotalDays / SynodicMonthDays * FullCircleDeg;
        double rightAscension = Normalize(sun + elongation);
        double declination = Math.Round(ObliquityDeg * Math.Sin(double.DegreesToRadians(rightAscension)), 2);
        double illumination = 50d * (1d - Math.Cos(double.DegreesToRadians(elongation)));

        DateTimeOffset midnight = context.Night.Start.AddMinutes(context.Minutes / 2);
        double hourAngle = sun + 180d + ((hour - midnight).TotalHours * DegreesPerHour) - rightAscension;
        double latitudeRadians = double.DegreesToRadians(latitude);
        double declinationRadians = double.DegreesToRadians(declination);
        double vertical = Math.Sin(latitudeRadians) * Math.Sin(declinationRadians);
        double horizontal = Math.Cos(latitudeRadians) * Math.Cos(declinationRadians) * Math.Cos(double.DegreesToRadians(hourAngle));
        return new MoonHour(
            siteId: context.Night.SiteId,
            start: hour,
            isUp: vertical + horizontal > 0d,
            illumination: Math.Round((decimal)illumination),
            rightAscensionDeg: rightAscension,
            declinationDeg: declination
        );
    }
    public static List<MoonHour> Generate(NightSchedule schedule, Catalog catalog)
    {
        //The weather already covers every hour that a night touches.
        IEnumerable<MoonHour> hours = schedule.Nights.SelectMany(
            collectionSelector: n => n.Weather,
            resultSelector: MoonHour(NightContext night, WeatherForecastHour weather) =>
            {
                return HourOf(night, catalog.SiteProfiles[night.SiteIndex].Latitude, weather.Start);
            }
        );
        return hours.ToList();
    }
}