using CsCheck;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests;

public sealed class NightPlanCheckerTests
{
    #region Static
    private static DraftAssignment Place(PlanningBlock block, int start, int instrument = Nights.Imager, int telescope = Nights.Telescope)
    {
        return new DraftAssignment(block.Id, telescope, instrument, Nights.At(start), Nights.At(start + block.DurationMinutes));
    }
    private static PlanningBlock Scheduled(int id, params PlanningDependency[] dependencies)
    {
        return Nights.Block(id, dependencies: dependencies) with
        {
            Status = ObservationBlockStatus.Scheduled,
        };
    }
    private static PlanningSnapshot WithQuota(PlanningSnapshot snapshot, int remainingMinutes)
    {
        return snapshot with
        {
            Programs = [new PlanningProgram(Nights.Program, ProgramCategory.B, remainingMinutes)],
        };
    }
    private static string Describe(IReadOnlyList<RuleViolation> violations)
    {
        return string.Join(' ', violations.Select(v => $"{v.Rule}:{v.BlockId}"));
    }
    public static IEnumerable<string> Strategies()
    {
        return PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    [Test]
    [MethodDataSource(nameof(Strategies))]
    public void Check_AcceptsBuiltPlans(string strategy)
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            NightPlanDraft draft = NightPlanBuilder.Build(snapshot, strategy, optimizeOrder: false, CancellationToken.None);
            return NightPlanChecker.Check(snapshot, draft.Assignments).Count == 0;
        }, iter: 1_000);
    }

    [Test]
    public async Task Check_ReportsWithdrawnBlockAndSpentQuota()
    {
        //Arrange
        PlanningBlock withdrawn = Nights.Block(1) with
        {
            Status = ObservationBlockStatus.Withdrawn,
        };
        PlanningBlock pending = Nights.Block(2);
        PlanningSnapshot snapshot = WithQuota(Nights.Snapshot(withdrawn, pending), remainingMinutes: 119);

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.Check(snapshot, [Place(withdrawn, 0), Place(pending, 60)]);
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I10:1 I9:1 I9:2");
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(59, "I9:1 I9:2")]
    public async Task CheckChange_DoesNotCountPublishedBlocksTwice(int remainingMinutes, string expected)
    {
        //Arrange: the minutes of the first block are reserved already, so only the second one needs the remaining quota.
        PlanningBlock published = Scheduled(1);
        PlanningBlock added = Nights.Block(2);
        PlanningSnapshot snapshot = WithQuota(Nights.Snapshot(published, added), remainingMinutes);

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(
            snapshot: snapshot,
            published: [Place(published, 0)],
            changed: [Place(published, 0), Place(added, 60)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo(expected);
    }

    [Test]
    public async Task CheckChange_RejectsBlockScheduledInAnotherPlan()
    {
        //Arrange
        PlanningBlock elsewhere = Scheduled(1);

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(
            snapshot: Nights.Snapshot(elsewhere),
            published: [],
            changed: [Place(elsewhere, 0)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I10:1");
    }

    [Test]
    public async Task CheckChange_ReportsDependentBlock_WhenPredecessorIsRemoved()
    {
        //Arrange
        PlanningBlock predecessor = Scheduled(1);
        PlanningBlock dependent = Scheduled(2, new PlanningDependency(1, LagMinutes: 0, PredecessorCompletedAt: null));

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(
            snapshot: Nights.Snapshot(predecessor, dependent),
            published: [Place(predecessor, 0), Place(dependent, 60)],
            changed: [Place(dependent, 60)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I8:2");
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(30, "I6:3")]
    public async Task CheckChange_IgnoresOldViolations_OnlyOfUntouchedBlocks(int start, string expected)
    {
        //Arrange: the first block runs now, so its start is in the past and its status is not pending.
        PlanningBlock running = Nights.Block(1) with
        {
            Status = ObservationBlockStatus.InProgress,
        };
        PlanningBlock added = Nights.Block(3);
        PlanningSnapshot snapshot = Nights.Snapshot(running, added) with
        {
            Now = Nights.At(20),
        };

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(
            snapshot: snapshot,
            published: [Place(running, 0)],
            changed: [Place(running, 0), Place(added, start)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo(expected);
    }

    [Test]
    public async Task CheckChange_ReportsMovedBlock_WhenItStillViolatesRule()
    {
        //Arrange: the forecast is missing for the whole night, the block was scheduled before that.
        PlanningBlock block = Scheduled(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Weather = [],
        };

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(snapshot, [Place(block, 0)], [Place(block, 60)]);
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I4:1");
    }

    [Test]
    public async Task CheckRollback_ReportsUntouchedBlock_WhenItViolatesCurrentRules()
    {
        //Arrange: the assignment stays where it is, but the forecast for it is gone.
        PlanningBlock block = Scheduled(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            Weather = [],
        };

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckRollback(snapshot, [Place(block, 0)], [Place(block, 0)]);
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I4:1");
    }

    [Test]
    [Arguments(60, "")]
    [Arguments(30, "I6:2")]
    [Arguments(0, "NOT_IN_PAST:2 I6:2")]
    public async Task CheckRollback_ExcusesOnlyBegunBlocks(int start, string expected)
    {
        //Arrange: the first block runs now, the second one returns to the plan.
        PlanningBlock running = Nights.Block(1) with
        {
            Status = ObservationBlockStatus.InProgress,
        };
        PlanningBlock restored = Nights.Block(2);
        PlanningSnapshot snapshot = Nights.Snapshot(running, restored) with
        {
            Now = Nights.At(20),
        };

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckRollback(
            snapshot: snapshot,
            published: [Place(running, 0)],
            restored: [Place(running, 0), Place(restored, start)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo(expected);
    }

    [Test]
    public async Task Check_ReportsUnknownTelescope()
    {
        //Arrange
        PlanningBlock block = Nights.Block(1);
        PlanningBlock other = Nights.Block(2);

        //Act
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.Check(
            snapshot: Nights.Snapshot(block, other),
            assignments: [Place(block, 0, telescope: 99), Place(other, 60, Nights.Spectrograph, telescope: 99)]
        );
        string described = Describe(violations);

        //Assert
        await Assert.That(described).IsEqualTo("I5:1 I5:2");
    }
    #endregion
}