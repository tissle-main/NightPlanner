using System.Globalization;
using CsCheck;
using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Ordering;

public sealed class OrderOptimizerTests
{
    #region Static
    private static NightPlanDraft Build(PlanningSnapshot snapshot, string strategy = PlanningStrategies.Default, bool optimizeOrder = true)
    {
        return NightPlanBuilder.Build(snapshot, strategy, optimizeOrder, CancellationToken.None);
    }
    private static string Describe(NightPlanDraft draft)
    {
        return string.Join(' ', draft.Assignments.Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{a.BlockId}@{a.InstrumentId}:{a.Start:HH:mm}-{a.End:HH:mm}")
        ));
    }
    public static IEnumerable<string> Strategies()
    {
        return PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Build_GroupsBlocksOfOneTarget()
    {
        //Arrange: in the order of identifiers the telescope turns three times, 5 minutes each.
        PlanningBlock[] blocks =
        [
            Nights.Block(1),
            Nights.Block(2, target: Nights.DistantTarget),
            Nights.Block(3),
            Nights.Block(4, target: Nights.DistantTarget),
        ];
        PlanningSnapshot snapshot = Nights.SnapshotOfBothTargets(blocks);

        //Act
        NightPlanDraft draft = Build(snapshot);
        List<int> targets = draft.Assignments.Select(a => snapshot.Blocks.Single(b => b.Id == a.BlockId).TargetId).ToList();

        //Assert
        await Assert.That(draft.Optimization).IsEqualTo(new OrderOptimization(
            OverheadMinutesBefore: 15,
            OverheadMinutesReordered: 5,
            OverheadMinutesAfter: 5,
            PlanValueBefore: 240m,
            PlanValueAfter: 240m
        ));
        await Assert.That(targets[0] == targets[1] && targets[2] == targets[3]).IsTrue();
        await Assert.That(draft.Assignments[^1].End).IsEqualTo(Nights.At(245));
    }

    [Test]
    public async Task Build_GivesReleasedTimeToNewBlocks()
    {
        //Arrange: 480 minutes hold four blocks and either three turns (15 minutes) or one turn and the short block.
        PlanningBlock lessUrgent = Nights.Block(5, duration: 5) with
        {
            SubmittedOn = new DateOnly(2026, 3, 20),
        };
        PlanningBlock[] blocks =
        [
            Nights.Block(1, duration: 120),
            Nights.Block(2, duration: 115, target: Nights.DistantTarget),
            Nights.Block(3, duration: 115),
            Nights.Block(4, duration: 115, target: Nights.DistantTarget),
            lessUrgent,
        ];
        PlanningSnapshot snapshot = Nights.SnapshotOfBothTargets(blocks);

        //Act
        NightPlanDraft plain = Build(snapshot, optimizeOrder: false);
        NightPlanDraft optimized = Build(snapshot);

        //Assert
        await Assert.That(plain.Optimization).IsNull();
        await Assert.That(plain.Unscheduled.Single().BlockId).IsEqualTo(5);
        await Assert.That(optimized.Unscheduled).IsEmpty();
        await Assert.That(optimized.Optimization!.PlanValueAfter).IsEqualTo(optimized.Optimization.PlanValueBefore + 5m);
    }

    [Test]
    public async Task Build_KeepsTimeCriticalBlockInItsWindow()
    {
        //Arrange: the block of the distant target can only start between the two others, so nothing can be improved.
        PlanningBlock timeCritical = Nights.Block(2, target: Nights.DistantTarget) with
        {
            EarliestStart = Nights.At(65),
            LatestStart = Nights.At(65),
        };
        PlanningBlock last = Nights.Block(3, duration: 300);
        PlanningSnapshot snapshot = Nights.SnapshotOfBothTargets(Nights.Block(1), timeCritical, last);

        //Act
        NightPlanDraft draft = Build(snapshot);

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo("1@1:22:00-23:00 2@1:23:05-00:05 3@1:00:10-05:10");
        await Assert.That(draft.Optimization!.OverheadMinutesReordered).IsEqualTo(10);
    }

    [Test]
    [MethodDataSource(nameof(Strategies))]
    public void Build_FollowsAllRulesAndLosesNothing_OnRandomNights(string strategy)
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            NightPlanDraft plain = Build(snapshot, strategy, optimizeOrder: false);
            NightPlanDraft draft = Build(snapshot, strategy);
            OrderOptimization optimization = draft.Optimization!;
            HashSet<int> planned = draft.Assignments.Select(a => a.BlockId).ToHashSet();
            bool keepsBlocks = plain.Assignments.All(a => planned.Contains(a.BlockId));
            bool reports = optimization.PlanValueBefore == plain.PlanValue && optimization.PlanValueAfter == draft.PlanValue;
            bool improves = optimization.OverheadMinutesReordered <= optimization.OverheadMinutesBefore && draft.PlanValue >= plain.PlanValue;
            HashSet<int> unscheduled = draft.Unscheduled.Select(u => u.BlockId).ToHashSet();
            bool full = snapshot.Blocks.Where(b => unscheduled.Contains(b.Id)).All(b => !PlanOracle.CanAdd(snapshot, b, draft.Assignments));
            return keepsBlocks && reports && improves && full && PlanOracle.IsValid(snapshot, draft.Assignments);
        }, iter: 2_000);
    }

    [Test]
    public void Build_DoesNotDependOnOrderOfData()
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            PlanningSnapshot reversed = snapshot with
            {
                Telescopes = snapshot.Telescopes.Reverse().ToList(),
                Targets = snapshot.Targets.Reverse().ToList(),
                Blocks = snapshot.Blocks.Reverse().ToList(),
            };
            return Describe(Build(snapshot)) == Describe(Build(reversed));
        }, iter: 1_000);
    }

    [Test]
    public void Reorder_IsNeverBetterThanExhaustiveSearch()
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            PlanState plan = new(new NightConditions(snapshot));
            PlacementSearch search = new(RuleSet.Standard, plan);
            new BaselineStrategy().Fill(plan, search, CancellationToken.None);
            new OrderOptimizer(RuleSet.Standard, plan, search).Reorder(CancellationToken.None);
            return snapshot.Telescopes.Where(t => plan.OnTelescope(t.Id).Count <= 7).All(
                t => ExhaustiveOrder.FindSmallestOverhead(plan, t.Id) <= PlanOverhead.MinutesOn(t.Id, plan, RuleSet.Standard)
            );
        }, iter: 1_000);
    }

    [Test]
    public async Task Build_ReducesOverhead_OnMediumData()
    {
        //Arrange
        PlanningSnapshot snapshot = MediumNight.Snapshot(siteId: 1, nightsAhead: 40);

        //Act
        NightPlanDraft draft = Build(snapshot);

        //Assert
        await Assert.That(draft.Optimization!.OverheadMinutesReordered).IsLessThan(draft.Optimization.OverheadMinutesBefore);
        await Assert.That(PlanOracle.IsValid(snapshot, draft.Assignments)).IsTrue();
    }
    #endregion
}