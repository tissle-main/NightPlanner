using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Weather;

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
    public const decimal ClosingHumidity = 85m;
    public const decimal ClosingWindSpeed = 15m;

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
    public long Id { get; private set; }
    public int SiteId { get; private set; } = siteId;
    public DateTimeOffset Start { get; private set; } = RequireWholeHour(start);
    public decimal CloudCover { get; private set; } = Guard.InRange(
        value: cloudCover,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ForecastCloudCoverInvalid,
        name: "Cloud cover"
    );
    public decimal Seeing { get; private set; } = Guard.Positive(seeing, ErrorCodes.ForecastSeeingInvalid, "Seeing");
    public decimal Humidity { get; private set; } = Guard.InRange(
        value: humidity,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ForecastHumidityInvalid,
        name: "Humidity"
    );
    public decimal WindSpeed { get; private set; } = Guard.AtLeast(windSpeed, 0m, ErrorCodes.ForecastWindSpeedInvalid, "Wind speed");
    public DateTimeOffset End
    {
        get => Start.AddHours(1);
    }
    public TimeInterval Interval
    {
        get => new(Start, End);
    }
    public bool IsSiteClosed
    {
        get => Humidity > ClosingHumidity || WindSpeed > ClosingWindSpeed;
    }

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