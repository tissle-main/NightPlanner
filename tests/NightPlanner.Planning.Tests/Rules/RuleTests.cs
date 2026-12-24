using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Rules;

public sealed class RuleTests
{
    [Test]
    [Arguments(0, 60, "")]
    [Arguments(420, 60, "")]
    [Arguments(-1, 60, "I1:1 I2:1 I4:1")]
    [Arguments(421, 60, "I1:1 I2:1 I4:1")]
    [Arguments(0, 59, "I1:1")]
    public async Task NightBounds_RequireDurationInsideNight(int start, int duration, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1);

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start, duration: duration));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(59, "I2:1")]
    [Arguments(61, "I2:1")]
    [Arguments(130, "I2:1")]
    [Arguments(180, "")]
    public async Task Visibility_RequiresOneWindowForWholeBlock(int start, string expected)
    {
        //Arrange: the first window is exactly as long as the block, the second one starts after a gap.
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            VisibilityWindows =
            [
                new VisibilityWindow(Nights.Target, nightId: 1, Nights.At(60), Nights.At(120)),
                new VisibilityWindow(Nights.Target, nightId: 1, Nights.At(140), Nights.At(300)),
            ],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(99, "I3:1")]
    [Arguments(100, "")]
    [Arguments(130, "")]
    [Arguments(131, "I3:1")]
    public async Task StartConstraint_IncludesBothBounds(int start, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1) with
        {
            EarliestStart = Nights.At(100),
            LatestStart = Nights.At(130),
        };

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(30, 1.2, 85, 15, "")]
    [Arguments(30.01, 1.2, 85, 15, "I4:1")]
    [Arguments(30, 1.21, 85, 15, "I4:1")]
    [Arguments(30, 1.2, 85.01, 15, "I4:1")]
    [Arguments(30, 1.2, 85, 15.01, "I4:1")]
    public async Task Weather_AllowsValuesUpToLimits(double cloudCover, double seeing, double humidity, double windSpeed, string expected)
    {
        //Arrange: the block touches the second hour with its last minute only.
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Weather = [Nights.Hour(0), Nights.Hour(1, (decimal)cloudCover, (decimal)seeing, (decimal)humidity, (decimal)windSpeed)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start: 1));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0, "")]
    [Arguments(1, "I4:1")]
    [Arguments(119, "I4:1")]
    [Arguments(120, "")]
    public async Task Weather_RejectsTimeWithoutForecast(int start, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Weather = [Nights.Hour(0), Nights.Hour(2)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Nights.Spectrograph, "")]
    [Arguments(Nights.Imager, "I5:1")]
    [Arguments(99, "I5:1")]
    public async Task InstalledInstrument_HasToCoverAllRequirements(int instrumentId, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1) with
        {
            RequiredCapabilities = ["slit:1.0", "spectroscopy"],
        };
        InstrumentSlot slot = new(Nights.Telescope, instrumentId);

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start: 0, slot));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(59, "I6:2-1")]
    [Arguments(10, "I6:2-1")]
    [Arguments(0, "I6:2-1")]
    public async Task TelescopeOverlap_AllowsTouchingIntervals(int secondStart, string expected)
    {
        //Arrange
        PlanningBlock first = Nights.Block(1);
        PlanningBlock second = Nights.Block(2, duration: 20);

        //Act
        string violations = Nights.Violations(
            snapshot: Nights.Snapshot(first, second),
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(second, secondStart),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(55, "")]
    [Arguments(54, "I7:2-1")]
    public async Task ChangeOver_FollowsSpecificationExample(int spectrographStart, string expected)
    {
        //Arrange: 22:00-22:40 on the imager, the spectrograph can start at 22:55.
        PlanningBlock first = Nights.Block(1, duration: 40);
        PlanningBlock second = Nights.Block(2, capability: "spectroscopy");

        //Act
        string violations = Nights.Violations(
            snapshot: Nights.Snapshot(first, second),
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(second, spectrographStart, Nights.SpectrographSlot),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(90, "")]
    [Arguments(89, "I8:2")]
    public async Task Dependency_CountsLagFromPlannedPredecessor(int start, string expected)
    {
        //Arrange
        PlanningBlock first = Nights.Block(1);
        PlanningBlock second = Nights.Block(2, dependencies: new PlanningDependency(1, LagMinutes: 30, PredecessorCompletedAt: null));

        //Act
        string violations = Nights.Violations(Nights.Snapshot(first, second), Nights.Assignment(first, start: 0), Nights.Assignment(second, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(20, "")]
    [Arguments(19, "I8:2")]
    public async Task Dependency_CountsLagFromCompletedPredecessor(int start, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(2, dependencies: new PlanningDependency(1, LagMinutes: 30, Nights.At(-10)));

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    public async Task Dependency_RejectsPredecessorOutsidePlan()
    {
        //Arrange
        PlanningBlock block = Nights.Block(2, dependencies: new PlanningDependency(1, LagMinutes: 0, PredecessorCompletedAt: null));

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start: 0));

        //Assert
        await Assert.That(violations).IsEqualTo("I8:2");
    }

    [Test]
    [Arguments(null)]
    [Arguments(10)]
    public async Task Dependency_IsUnmet_WhenLagIsLongerThanAnyNight(int? completedMinute)
    {
        //Arrange
        DateTimeOffset? completedAt = completedMinute is int minute ? Nights.At(minute) : null;
        PlanningBlock first = Nights.Block(1);
        PlanningBlock second = Nights.Block(2, dependencies: new PlanningDependency(1, LagMinutes: int.MaxValue, completedAt));

        //Act
        string violations = Nights.Violations(
            snapshot: Nights.Snapshot(first, second),
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(second, start: 120),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo("I8:2");
    }

    [Test]
    [Arguments(30, "")]
    [Arguments(45, "I9:1")]
    public async Task Quota_FollowsSpecificationExample(int duration, string expected)
    {
        //Arrange: 600 allocated, 420 used and 150 reserved leave 30 minutes.
        PlanningBlock block = Nights.Block(1, duration);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Programs = [new PlanningProgram(Nights.Program, ProgramCategory.B, RemainingMinutes: 600 - 420 - 150)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start: 0));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(120, "")]
    [Arguments(119, "I9:1 I9:2")]
    public async Task Quota_SumsBlocksOfProgram(int remainingMinutes, string expected)
    {
        //Arrange
        PlanningBlock first = Nights.Block(1);
        PlanningBlock second = Nights.Block(2);
        PlanningSnapshot snapshot = Nights.Snapshot(first, second) with
        {
            Programs = [new PlanningProgram(Nights.Program, ProgramCategory.B, remainingMinutes)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(first, start: 0), Nights.Assignment(second, start: 60));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(ObservationBlockStatus.Pending, "")]
    [Arguments(ObservationBlockStatus.Scheduled, "I10:1")]
    [Arguments(ObservationBlockStatus.InProgress, "I10:1")]
    [Arguments(ObservationBlockStatus.Withdrawn, "I10:1")]
    public async Task SingleAssignment_AllowsOnlyPendingBlocks(ObservationBlockStatus status, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1) with
        {
            Status = status,
        };

        //Act
        string violations = Nights.Violations(Nights.Snapshot(block), Nights.Assignment(block, start: 0));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Nights.Imager, 45, "")]
    [Arguments(Nights.Imager, 44, "I12:2-1")]
    [Arguments(Nights.Spectrograph, 55, "")]
    [Arguments(Nights.Spectrograph, 54, "I7:2-1")]
    [Arguments(Nights.Spectrograph, 44, "I7:2-1 I12:2-1")]
    public async Task Slew_FollowsSpecificationExample(int instrumentId, int secondStart, string expected)
    {
        //Arrange: 22:00-22:40 on the first target, the second one is 5 minutes away.
        PlanningBlock first = Nights.Block(1, duration: 40);
        string capability = instrumentId == Nights.Imager ? "imaging" : "spectroscopy";
        PlanningBlock second = Nights.Block(2, capability: capability, target: Nights.DistantTarget);

        //Act
        string violations = Nights.Violations(
            snapshot: Nights.SnapshotOfBothTargets(first, second),
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(second, secondStart, new InstrumentSlot(Nights.Telescope, instrumentId)),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    public async Task Slew_IsNotCheckedAroundTargetOfOpportunity()
    {
        //Arrange: nothing separates the target of opportunity from its neighbours, and it separates them from each other.
        PlanningBlock first = Nights.Block(1, duration: 40);
        PlanningBlock opportunity = Opportunities.Block(2, duration: 5, windowStart: 40, deadline: 45) with
        {
            TargetId = Nights.DistantTarget,
        };
        PlanningBlock last = Nights.Block(3, target: Nights.DistantTarget);

        //Act
        string violations = Nights.Violations(
            snapshot: Nights.SnapshotOfBothTargets(first, opportunity, last),
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(opportunity, start: 40),
                Nights.Assignment(last, start: 45),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo("");
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(59, "I11:2-1")]
    public async Task InstrumentOverlap_IsCheckedAcrossTelescopes(int secondStart, string expected)
    {
        //Arrange: the domain model does not allow this configuration, imported schedules may contain it.
        PlanningBlock first = Nights.Block(1);
        PlanningBlock second = Nights.Block(2);
        PlanningInstrument imager = new(Nights.Imager, ["imaging"]);
        PlanningTelescope telescope = new(Nights.Telescope, Nights.ChangeOverMinutes, Nights.SlewRateDegPerMin, Nights.SettleMinutes, [imager]);
        PlanningSnapshot snapshot = Nights.Snapshot(first, second) with
        {
            Telescopes =
            [
                telescope,
                telescope with
                {
                    Id = 2,
                },
            ],
        };

        //Act
        string violations = Nights.Violations(
            snapshot: snapshot,
            assignments:
            [
                Nights.Assignment(first, start: 0),
                Nights.Assignment(second, secondStart, new InstrumentSlot(2, Nights.Imager)),
            ]
        );

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(30, "NOT_IN_PAST:1")]
    [Arguments(31, "")]
    public async Task NotInPast_RoundsCurrentTimeUp(int start, string expected)
    {
        //Arrange
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Now = Nights.At(30).AddSeconds(1),
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }
}