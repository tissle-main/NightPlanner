using NightPlanner.Domain.Moon;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Rules;

public sealed class MoonRuleTests
{
    #region Static
    private static PlanningBlock Limited(decimal? maxIllumination = null, double? minDistance = null)
    {
        return Nights.Block(1) with
        {
            MaxMoonIllumination = maxIllumination,
            MinMoonDistanceDeg = minDistance,
        };
    }
    private static string Violations(PlanningBlock block, int start, params MoonHour[] moon)
    {
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Moon = moon,
        };
        return Nights.Violations(snapshot, Nights.Assignment(block, start));
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(40, true, "")]
    [Arguments(40.1, true, "I14:1")]
    [Arguments(100, false, "")]
    public async Task Moon_ComparesIllumination_OnlyAboveHorizon(decimal illumination, bool isUp, string expected)
    {
        //Act
        string violations = Violations(Limited(maxIllumination: 40m), start: 0, Nights.MoonHour(0, isUp, illumination));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(49.9, true, "I14:1")]
    [Arguments(50, true, "")]
    [Arguments(50.1, true, "")]
    [Arguments(20, false, "")]
    public async Task Moon_ComparesDistance_OnlyAboveHorizon(double moonDeclination, bool isUp, string expected)
    {
        //Arrange: the target is at declination 20 on the same meridian, so the distance is the difference of declinations.
        MoonHour moon = Nights.MoonHour(0, isUp, illumination: 100m, rightAscensionDeg: 10d, moonDeclination);

        //Act
        string violations = Violations(Limited(minDistance: 30d), start: 0, moon);

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    public async Task Moon_ComparesAngularDistance_NotDifferenceOfCoordinates()
    {
        //Arrange: example 7 of the specification, 30 degrees of right ascension at declination 20 are 28.1 degrees of the sky.
        MoonHour moon = Nights.MoonHour(0, isUp: true, illumination: 0m, rightAscensionDeg: 40d, declinationDeg: 20d);

        //Act
        string near = Violations(Limited(minDistance: 29d), start: 0, moon);
        string far = Violations(Limited(minDistance: 28d), start: 0, moon);

        //Assert
        await Assert.That(near).IsEqualTo("I14:1");
        await Assert.That(far).IsEqualTo("");
    }

    [Test]
    public async Task Moon_RequiresBothLimits()
    {
        //Arrange
        PlanningBlock block = Limited(maxIllumination: 40m, minDistance: 30d);

        //Act
        string bright = Violations(block, start: 0, Nights.MoonHour(0, illumination: 50m, declinationDeg: 80d));
        string close = Violations(block, start: 0, Nights.MoonHour(0, illumination: 10m));
        string suitable = Violations(block, start: 0, Nights.MoonHour(0, illumination: 10m, declinationDeg: 80d));

        //Assert
        await Assert.That(bright).IsEqualTo("I14:1");
        await Assert.That(close).IsEqualTo("I14:1");
        await Assert.That(suitable).IsEqualTo("");
    }

    [Test]
    [Arguments(0, "")]
    [Arguments(1, "I14:1")]
    [Arguments(119, "I14:1")]
    [Arguments(120, "")]
    public async Task Moon_ChecksEveryHourOfAssignment(int start, string expected)
    {
        //Act: the Moon is bright from 23:00 to 24:00.
        string violations = Violations(
            block: Limited(maxIllumination: 40m),
            start: start,
            moon: [Nights.MoonHour(0), Nights.MoonHour(1, illumination: 90m), Nights.MoonHour(2)]
        );

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0, "")]
    [Arguments(1, "I14:1")]
    [Arguments(60, "I14:1")]
    [Arguments(120, "")]
    public async Task Moon_RejectsTimeWithoutData_OnlyForLimitedBlocks(int start, string expected)
    {
        //Arrange
        MoonHour[] moon = [Nights.MoonHour(0, isUp: false), Nights.MoonHour(2, isUp: false)];

        //Act
        string limited = Violations(Limited(minDistance: 0d), start, moon);
        string unlimited = Violations(Nights.Block(1), start, moon);

        //Assert
        await Assert.That(limited).IsEqualTo(expected);
        await Assert.That(unlimited).IsEqualTo("");
    }

    [Test]
    public async Task Moon_AppliesToTargetOfOpportunity()
    {
        //Arrange
        PlanningBlock block = Opportunities.Block(1, duration: 60, windowStart: 0, deadline: 120) with
        {
            MaxMoonIllumination = 40m,
        };

        //Act
        string violations = Violations(block, start: 0, Nights.MoonHour(0, illumination: 41m));

        //Assert
        await Assert.That(violations).IsEqualTo("I14:1");
    }

    [Test]
    public async Task Build_ReportsReasonsInOrderOfSpecification()
    {
        //Arrange: WEATHER goes before MOON, MOON before MAINTENANCE and MAINTENANCE before DEPENDENCY_UNMET.
        PlanningBlock limited = Limited(maxIllumination: 40m) with
        {
            Dependencies = [new PlanningDependency(99, LagMinutes: 0, PredecessorCompletedAt: null)],
        };
        PlanningBlock unlimited = limited with
        {
            Id = 2,
            MaxMoonIllumination = null,
        };
        PlanningBlock cloudy = limited with
        {
            Id = 3,
            MaxCloudCover = 5m,
        };
        PlanningSnapshot snapshot = Nights.Snapshot(limited, unlimited, cloudy) with
        {
            MaintenanceWindows = [Nights.Maintenance(0, Nights.Hours * 60)],
        };

        //Act
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, PlanningStrategies.Default, optimizeOrder: false, CancellationToken.None);

        //Assert
        string reasons = string.Join(' ', draft.Unscheduled.OrderBy(u => u.BlockId).Select(u => $"{u.BlockId}={u.Reason}"));
        await Assert.That(reasons).IsEqualTo("1=MOON 2=MAINTENANCE 3=WEATHER");
    }
    #endregion
}