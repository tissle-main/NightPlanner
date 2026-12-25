using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Tests.Sites;

public sealed class MaintenanceWindowTests
{
    #region Static
    private const int MaxMinutes = MaintenanceWindow.MaxDays * 24 * 60;

    private static readonly DateTimeOffset Start = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);

    private static TimeInterval Interval(int start, int end)
    {
        return new TimeInterval(Start.AddMinutes(start), Start.AddMinutes(end));
    }
    private static DomainException? Catch(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch(DomainException exception)
        {
            return exception;
        }
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(MaxMinutes + 1)]
    public async Task Constructor_Throws_WhenLengthIsInvalid(int minutes)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new MaintenanceWindow(telescopeId: 1, Start, Start.AddMinutes(minutes));
        });

        //Assert
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Validation);
    }

    [Test]
    public async Task Constructor_AcceptsLongestWindow()
    {
        //Act
        MaintenanceWindow window = new(telescopeId: 1, Start, Start.AddMinutes(MaxMinutes));

        //Assert
        await Assert.That(window.Interval).IsEqualTo(Interval(0, MaxMinutes));
    }

    [Test]
    public async Task RequireNotEnded_Throws_WhenWindowEndsNow()
    {
        //Arrange
        MaintenanceWindow window = new(telescopeId: 1, Start, Start.AddHours(1));

        //Act
        window.RequireNotEnded(Start.AddMinutes(59));
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            window.RequireNotEnded(Start.AddHours(1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.MaintenanceInPast);
    }

    [Test]
    [Arguments(-60, -60, -30, false)]
    [Arguments(60, 60, 60, false)]
    [Arguments(-59, -59, -30, true)]
    [Arguments(-120, -30, -20, true)]
    [Arguments(-120, -60, -20, false)]
    [Arguments(-60, -60, 0, true)]
    public async Task RequireNoRunning_ThrowsConflict_WhenObservationMeetsWindow(int planned, int startedAt, int now, bool conflicts)
    {
        //Arrange: an observation of an hour that is on time, started late or has not ended in time.
        MaintenanceWindow window = new(telescopeId: 1, Start, Start.AddHours(1));

        //Act
        DomainException? exception = Catch(void() =>
        {
            window.RequireNoRunning(observationBlockId: 7, Interval(planned, planned + 60), Start.AddMinutes(startedAt), Start.AddMinutes(now));
        });

        //Assert
        await Assert.That(exception?.Code).IsEqualTo(conflicts ? ErrorCodes.MaintenanceObservationRunning : null);
        await Assert.That(exception?.Kind).IsEqualTo(conflicts ? DomainErrorKind.Conflict : null);
    }

    [Test]
    [Arguments(-120, -60, false)]
    [Arguments(-120, -59, true)]
    [Arguments(-30, -60, true)]
    [Arguments(-120, 59, true)]
    [Arguments(-120, 60, false)]
    public async Task RequireStartAllowed_ThrowsConflict_WhenObservationWouldMeetWindow(int planned, int now, bool conflicts)
    {
        //Arrange
        MaintenanceWindow window = new(telescopeId: 1, Start, Start.AddHours(1));

        //Act
        DomainException? exception = Catch(void() =>
        {
            window.RequireStartAllowed(observationBlockId: 7, Interval(planned, planned + 60), Start.AddMinutes(now));
        });

        //Assert
        await Assert.That(exception?.Code).IsEqualTo(conflicts ? ErrorCodes.TelescopeInMaintenance : null);
        await Assert.That(exception?.Kind).IsEqualTo(conflicts ? DomainErrorKind.Conflict : null);
    }
    #endregion
}