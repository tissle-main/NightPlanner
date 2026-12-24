using NightPlanner.Domain.Common;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Planning.Tests.Reports;

public sealed class SiteClosureTests
{
    #region Static
    private static readonly DateTimeOffset Evening = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);

    private static WeatherForecastHour Hour(int offset, decimal humidity = 40m, decimal windSpeed = 5m)
    {
        return new WeatherForecastHour(siteId: 1, Evening.AddHours(offset), cloudCover: 100m, seeing: 3m, humidity, windSpeed);
    }
    #endregion

    #region Instance
    [Test]
    public async Task MinutesOf_CountsClosedHoursAndHoursWithoutForecast(CancellationToken cancellationToken)
    {
        //Arrange: open, too humid, no forecast, too windy; the night crosses midnight UTC.
        TimeInterval night = new(Evening, Evening.AddHours(4));

        //Act
        int closed = SiteClosure.MinutesOf(night, [Hour(0), Hour(1, humidity: 86m), Hour(3, windSpeed: 15.1m)]);

        //Assert
        await Assert.That(closed).IsEqualTo(180);
    }

    [Test]
    public async Task MinutesOf_CutsHoursAtNightBounds(CancellationToken cancellationToken)
    {
        //Arrange: 22:20-00:10, the hour from 23:00 is closed; the hours around the night only touch it.
        TimeInterval night = new(Evening.AddMinutes(20), Evening.AddMinutes(130));

        //Act
        int closed = SiteClosure.MinutesOf(night, [Hour(-1), Hour(0), Hour(1, humidity: 90m), Hour(2), Hour(3)]);

        //Assert
        await Assert.That(closed).IsEqualTo(60);
    }

    [Test]
    public async Task MinutesOf_IsWholeNight_WithoutForecast(CancellationToken cancellationToken)
    {
        //Arrange
        TimeInterval night = new(Evening, Evening.AddMinutes(615));

        //Act
        int closed = SiteClosure.MinutesOf(night, []);

        //Assert
        await Assert.That(closed).IsEqualTo(615);
    }
    #endregion
}