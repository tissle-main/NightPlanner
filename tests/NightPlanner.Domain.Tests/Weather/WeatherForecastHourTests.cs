using NightPlanner.Domain.Common;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Domain.Tests.Weather;

public sealed class WeatherForecastHourTests
{
    #region Static
    private static readonly DateTimeOffset Hour = new(2026, 3, 15, 1, 0, 0, TimeSpan.Zero);

    private static WeatherForecastHour Create(decimal humidity = 40m, decimal windSpeed = 5m, decimal cloudCover = 10m)
    {
        return new WeatherForecastHour(1, Hour, cloudCover, seeing: 0.8m, humidity, windSpeed);
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(85, 15, false)]
    [Arguments(85.1, 15, true)]
    [Arguments(85, 15.1, true)]
    public async Task IsSiteClosed_UsesStrictThresholds(decimal humidity, decimal windSpeed, bool expected)
    {
        //Arrange
        WeatherForecastHour forecast = Create(humidity: humidity, windSpeed: windSpeed);

        //Act
        bool closed = forecast.IsSiteClosed;

        //Assert
        await Assert.That(closed).IsEqualTo(expected);
    }

    [Test]
    public async Task Constructor_Throws_WhenStartIsNotAWholeHour()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new WeatherForecastHour(1, Hour.AddMinutes(30), cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ForecastHourNotAligned);
    }

    [Test]
    public async Task Replace_TakesValuesOfNewerForecast()
    {
        //Arrange
        WeatherForecastHour forecast = Create(cloudCover: 10m);

        //Act
        forecast.Replace(Create(cloudCover: 70m));

        //Assert
        await Assert.That(forecast.CloudCover).IsEqualTo(70m);
    }

    [Test]
    public async Task Replace_Throws_WhenNewerForecastIsForAnotherHour()
    {
        //Arrange
        WeatherForecastHour forecast = Create();
        WeatherForecastHour other = new(1, Hour.AddHours(1), cloudCover: 70m, seeing: 0.8m, humidity: 40m, windSpeed: 5m);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            forecast.Replace(other);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ForecastHourMismatch);
    }
    #endregion
}