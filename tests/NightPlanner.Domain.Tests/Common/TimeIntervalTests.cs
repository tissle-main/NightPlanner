using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Tests.Common;

public sealed class TimeIntervalTests
{
    #region Static
    private static readonly DateTimeOffset Evening = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);
    #endregion

    #region Instance
    [Test]
    public async Task Overlaps_IsFalse_WhenIntervalsOnlyTouch()
    {
        //Arrange
        TimeInterval first = new(Evening, Evening.AddHours(1));
        TimeInterval second = new(Evening.AddHours(1), Evening.AddMinutes(90));

        //Act
        bool overlaps = first.Overlaps(second);

        //Assert
        await Assert.That(overlaps).IsFalse();
    }

    [Test]
    public async Task Overlaps_IsTrue_WhenIntervalsShareAMinute()
    {
        //Arrange
        TimeInterval first = new(Evening, Evening.AddHours(1));
        TimeInterval second = new(Evening.AddMinutes(59), Evening.AddMinutes(90));

        //Act
        bool overlaps = first.Overlaps(second);

        //Assert
        await Assert.That(overlaps).IsTrue();
    }

    [Test]
    public async Task Contains_IsTrue_WhenIntervalSharesBothBounds()
    {
        //Arrange
        TimeInterval night = new(Evening, Evening.AddHours(9));

        //Act
        bool contains = night.Contains(new TimeInterval(Evening, Evening.AddHours(9)));

        //Assert
        await Assert.That(contains).IsTrue();
    }

    [Test]
    public async Task DurationMinutes_CountsMinutesAcrossMidnight()
    {
        //Arrange
        TimeInterval interval = new(Evening.AddHours(1).AddMinutes(30), Evening.AddHours(2).AddMinutes(45));

        //Act
        int duration = interval.DurationMinutes;

        //Assert
        await Assert.That(duration).IsEqualTo(75);
    }

    [Test]
    public async Task Constructor_Throws_WhenEndIsNotAfterStart()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new TimeInterval(Evening, Evening);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.IntervalEmpty);
    }

    [Test]
    public async Task Constructor_Throws_WhenTimeHasSeconds()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new TimeInterval(Evening.AddSeconds(30), Evening.AddHours(1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TimeNotWholeMinute);
    }

    [Test]
    public async Task Constructor_Throws_WhenTimeIsNotUtc()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new TimeInterval(new DateTimeOffset(2026, 3, 14, 22, 0, 0, TimeSpan.FromHours(2)), Evening.AddHours(1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TimeNotUtc);
    }
    #endregion
}