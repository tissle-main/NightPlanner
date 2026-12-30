using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates plausible data about the Moon.</summary>
internal static class MoonGenerator
{
    /// <summary>Time between two new moons, in days.</summary>
    private const double SynodicMonthDays = 29.530588;

    /// <summary>Length of the year, in days.</summary>
    private const double YearDays = 365.2422;

    /// <summary>Full circle, in degrees.</summary>
    private const double FullCircleDeg = 360d;

    /// <summary>Rotation of the sky, in degrees per hour.</summary>
    private const double DegreesPerHour = 15d;

    /// <summary>Tilt of the ecliptic to the celestial equator, in degrees.</summary>
    private const double ObliquityDeg = 23.4;

    /// <summary>Known new moon from which the phase is counted.</summary>
    private static readonly DateTimeOffset NewMoon = new(2000, 1, 6, 18, 14, 0, TimeSpan.Zero);

    /// <summary>Known March equinox from which the position of the Sun is counted.</summary>
    private static readonly DateTimeOffset Equinox = new(2000, 3, 20, 7, 35, 0, TimeSpan.Zero);

    /// <summary>Rounds an angle and brings it into the range from 0 to 360 degrees.</summary>
    /// <param name="degrees">Angle, in degrees.</param>
    /// <returns>The angle from 0 inclusive to 360 degrees exclusive.</returns>
    private static double Normalize(double degrees)
    {
        double angle = Math.Round(degrees % FullCircleDeg, 2);
        double positive = angle < 0 ? angle + FullCircleDeg : angle;
        return positive >= FullCircleDeg ? 0d : positive;
    }

    /// <summary>Calculates the Moon for one hour of a night.</summary>
    /// <param name="context">Night with its generated data.</param>
    /// <param name="latitude">Latitude of the site, in degrees.</param>
    /// <param name="hour">Start of the hour, UTC.</param>
    /// <returns>The data about the Moon for the hour.</returns>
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

    /// <summary>Generates data for every hour that has a weather forecast.</summary>
    /// <param name="schedule">Generated nights.</param>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <returns>The data about the Moon by site and hour.</returns>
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