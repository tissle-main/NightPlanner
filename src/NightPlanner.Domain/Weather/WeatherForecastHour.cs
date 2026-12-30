using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Weather;

/// <summary>Weather forecast of a site for one hour.</summary>
/// <param name="siteId">Site the forecast is for.</param>
/// <param name="start">Start of the hour, UTC.</param>
/// <param name="cloudCover">Cloud cover, in percent.</param>
/// <param name="seeing">Atmospheric seeing, in arcseconds; smaller is better.</param>
/// <param name="humidity">Relative humidity, in percent.</param>
/// <param name="windSpeed">Wind speed.</param>
public sealed class WeatherForecastHour(
    int siteId,
    DateTimeOffset start,
    decimal cloudCover,
    decimal seeing,
    decimal humidity,
    decimal windSpeed
)
{
    #region Static
    /// <summary>Humidity above which the site closes, in percent.</summary>
    public const decimal ClosingHumidity = 85m;

    /// <summary>Wind speed above which the site closes.</summary>
    public const decimal ClosingWindSpeed = 15m;

    /// <summary>Requires the start of a UTC hour.</summary>
    /// <param name="start">Start of the hour to check, UTC.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The time is not the start of a UTC hour.</exception>
    private static DateTimeOffset RequireWholeHour(DateTimeOffset start)
    {
        Guard.UtcMinute(start, nameof(start));
        if(start.Minute != 0)
        {
            throw new DomainException(ErrorCodes.ForecastHourNotAligned, "A forecast interval must start at a whole UTC hour.");
        }
        return start;
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public long Id { get; private set; }

    /// <summary>Site the forecast is for.</summary>
    public int SiteId { get; private set; } = siteId;

    /// <summary>Start of the hour, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = RequireWholeHour(start);

    /// <summary>Cloud cover, in percent.</summary>
    public decimal CloudCover { get; private set; } = Guard.InRange(
        value: cloudCover,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ForecastCloudCoverInvalid,
        name: "Cloud cover"
    );

    /// <summary>Atmospheric seeing, in arcseconds; smaller is better.</summary>
    public decimal Seeing { get; private set; } = Guard.Positive(seeing, ErrorCodes.ForecastSeeingInvalid, "Seeing");

    /// <summary>Relative humidity, in percent.</summary>
    public decimal Humidity { get; private set; } = Guard.InRange(
        value: humidity,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ForecastHumidityInvalid,
        name: "Humidity"
    );

    /// <summary>Wind speed.</summary>
    public decimal WindSpeed { get; private set; } = Guard.AtLeast(windSpeed, 0m, ErrorCodes.ForecastWindSpeedInvalid, "Wind speed");

    /// <summary>End of the hour, UTC, exclusive.</summary>
    public DateTimeOffset End
    {
        get => Start.AddHours(1);
    }

    /// <summary>Hour of the forecast as an interval.</summary>
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    /// <summary>Whether the site is closed because of humidity or wind.</summary>
    public bool IsSiteClosed
    {
        get => Humidity > ClosingHumidity || WindSpeed > ClosingWindSpeed;
    }

    /// <summary>Takes the values of a newer forecast for the same site and hour.</summary>
    /// <param name="newer">Newer data for the same site and hour.</param>
    /// <exception cref="DomainException">The forecast is for another site or hour.</exception>
    public void Replace(WeatherForecastHour newer)
    {
        if(!IsSameHour(newer))
        {
            throw new DomainException(ErrorCodes.ForecastHourMismatch, "Only a forecast for the same site and hour can replace this one.");
        }
        CloudCover = newer.CloudCover;
        Seeing = newer.Seeing;
        Humidity = newer.Humidity;
        WindSpeed = newer.WindSpeed;

        bool IsSameHour(WeatherForecastHour other)
        {
            return other.SiteId == SiteId && other.Start == Start;
        }
    }
    #endregion
}