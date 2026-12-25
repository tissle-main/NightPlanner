using NightPlanner.Domain.Common;
using NightPlanner.Domain.Moon;

namespace NightPlanner.Domain.Tests.Moon;

public sealed class MoonHourTests
{
    #region Static
    private static readonly DateTimeOffset Hour = new(2026, 3, 15, 1, 0, 0, TimeSpan.Zero);

    private static MoonHour Create(int minute = 0, decimal illumination = 50m, double rightAscension = 10d, double declination = 20d)
    {
        return new MoonHour(siteId: 1, Hour.AddMinutes(minute), isUp: true, illumination, rightAscension, declination);
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(30, 50, 10, 20, ErrorCodes.MoonHourNotAligned)]
    [Arguments(0, -1, 10, 20, ErrorCodes.MoonIlluminationInvalid)]
    [Arguments(0, 101, 10, 20, ErrorCodes.MoonIlluminationInvalid)]
    [Arguments(0, 50, -1, 20, ErrorCodes.MoonRightAscensionInvalid)]
    [Arguments(0, 50, 360, 20, ErrorCodes.MoonRightAscensionInvalid)]
    [Arguments(0, 50, double.NaN, 20, ErrorCodes.MoonRightAscensionInvalid)]
    [Arguments(0, 50, 10, 91, ErrorCodes.MoonDeclinationInvalid)]
    [Arguments(0, 50, 10, double.NaN, ErrorCodes.MoonDeclinationInvalid)]
    public async Task Constructor_Throws_WhenValueIsInvalid(int minute, int illumination, double rightAscension, double declination, string expected)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = Create(minute, illumination, rightAscension, declination);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(expected);
    }

    [Test]
    public async Task Replace_TakesNewerValues_OnlyOfSameHour()
    {
        //Arrange
        MoonHour hour = Create();

        //Act
        hour.Replace(new MoonHour(siteId: 1, Hour, isUp: false, illumination: 7m, rightAscensionDeg: 1d, declinationDeg: 2d));
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            hour.Replace(Create(minute: 60));
        });

        //Assert
        await Assert.That((hour.IsUp, hour.Illumination, hour.RightAscensionDeg, hour.DeclinationDeg)).IsEqualTo((false, 7m, 1d, 2d));
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.MoonHourMismatch);
    }
    #endregion
}