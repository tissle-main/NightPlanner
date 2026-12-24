using System.Globalization;
using CsCheck;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests;

public sealed class NightPlanBuilderTests
{
    #region Static
    private static NightPlanDraft Build(PlanningSnapshot snapshot, string strategy = PlanningStrategies.Default)
    {
        return NightPlanBuilder.Build(snapshot, strategy, optimizeOrder: false, CancellationToken.None);
    }
    private static string Describe(NightPlanDraft draft)
    {
        IEnumerable<string> assignments = draft.Assignments.Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{a.BlockId}@{a.InstrumentId}:{a.Start:HH:mm}-{a.End:HH:mm}")
        );
        return string.Join(' ', assignments.Concat(draft.Unscheduled.Select(u => $"{u.BlockId}={u.Reason}")));
    }
    public static IEnumerable<string> Strategies()
    {
        return PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Baseline_PlacesHigherScoreFirst()
    {
        //Arrange
        PlanningBlock waiting = Nights.Block(2) with
        {
            SubmittedOn = new DateOnly(2026, 3, 10),
        };
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1), waiting, Nights.Block(3, capability: "spectroscopy"));

        //Act
        NightPlanDraft draft = Build(snapshot);

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo("2@1:22:00-23:00 1@1:23:00-00:00 3@2:00:15-01:15");
        await Assert.That(draft.PlanValue).IsEqualTo(60m + 68m + 60m);
    }

    [Test]
    public async Task LocalSearch_ReplacesShortBlock_WithMoreValuableLongOne()
    {
        //Arrange: a short block with a higher score comes first and leaves no room for the block that needs the whole night.
        PlanningBlock urgent = Nights.Block(1, duration: 30) with
        {
            SubmittedOn = new DateOnly(2026, 3, 10),
        };
        PlanningSnapshot snapshot = Nights.Snapshot(urgent, Nights.Block(2, duration: 480));

        //Act
        NightPlanDraft baseline = Build(snapshot, "baseline");
        NightPlanDraft improved = Build(snapshot, "local-search");
        string baselinePlan = Describe(baseline);
        string improvedPlan = Describe(improved);

        //Assert
        await Assert.That(baselinePlan).IsEqualTo("1@1:22:00-22:30 2=NO_FREE_TIME");
        await Assert.That(improvedPlan).IsEqualTo("2@1:22:00-06:00 1=NO_FREE_TIME");
    }

    [Test]
    public async Task LocalSearch_KeepsPredecessor_OfPlannedBlock()
    {
        //Arrange: the time-critical block is worth more than the short one, but the dependent block needs its predecessor.
        PlanningBlock predecessor = Nights.Block(1, duration: 30, program: 2) with
        {
            SubmittedOn = new DateOnly(2026, 2, 1),
        };
        PlanningDependency afterLag = new(1, LagMinutes: 400, PredecessorCompletedAt: null);
        PlanningBlock dependent = Nights.Block(2, duration: 30, dependencies: afterLag);
        PlanningBlock timeCritical = Nights.Block(3) with
        {
            EarliestStart = Nights.At(0),
            LatestStart = Nights.At(0),
        };
        PlanningSnapshot full = Nights.Snapshot(predecessor, dependent, timeCritical);
        PlanningSnapshot snapshot = full with
        {
            Programs = full.Programs.Append(new PlanningProgram(2, ProgramCategory.A, RemainingMinutes: 600)).ToList(),
        };
        PlanningSnapshot independent = snapshot with
        {
            Blocks = [predecessor, timeCritical],
        };

        //Act
        NightPlanDraft kept = Build(snapshot, "local-search");
        NightPlanDraft replaced = Build(independent, "local-search");
        string keptPlan = Describe(kept);
        string replacedPlan = Describe(replaced);

        //Assert
        await Assert.That(keptPlan).IsEqualTo("1@1:22:00-22:30 2@1:05:10-05:40 3=NO_FREE_TIME");
        await Assert.That(replacedPlan).IsEqualTo("3@1:22:00-23:00 1@1:23:00-23:30");
    }

    [Test]
    public void LocalSearch_IsNeverWorseThanBaseline_OnRandomNights()
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            return Build(snapshot, "local-search").PlanValue >= Build(snapshot, "baseline").PlanValue;
        }, iter: 5_000);
    }

    [Test]
    public async Task Build_PlansDependentBlock_AfterPredecessorWithLowerScore()
    {
        //Arrange: the dependent block has a higher score, so it is tried before its predecessor.
        PlanningBlock dependent = Nights.Block(1, dependencies: new PlanningDependency(2, LagMinutes: 30, PredecessorCompletedAt: null)) with
        {
            SubmittedOn = new DateOnly(2026, 3, 1),
        };

        //Act
        NightPlanDraft draft = Build(Nights.Snapshot(dependent, Nights.Block(2)));

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo("2@1:22:00-23:00 1@1:23:30-00:30");
    }

    [Test]
    public async Task Build_ReportsFirstStepWithoutOptions()
    {
        //Arrange
        PlanningBlock notVisible = Nights.Block(1, target: 2);
        PlanningBlock tooLate = Nights.Block(2) with
        {
            EarliestStart = Nights.At(430),
            LatestStart = Nights.At(450),
        };
        PlanningBlock cloudy = Nights.Block(3) with
        {
            MaxCloudCover = 5m,
        };
        PlanningBlock unmet = Nights.Block(4, dependencies: new PlanningDependency(1, LagMinutes: 0, PredecessorCompletedAt: null));
        PlanningBlock exhausted = Nights.Block(5, program: 2);
        PlanningBlock wholeNight = Nights.Block(6, duration: 480);
        PlanningBlock noRoom = Nights.Block(7, duration: 5);
        PlanningBlock noInstrument = Nights.Block(8, capability: "polarimetry");
        PlanningSnapshot snapshot = Nights.Snapshot(notVisible, tooLate, cloudy, unmet, exhausted, wholeNight, noRoom, noInstrument);

        //Act
        NightPlanDraft draft = Build(snapshot with
        {
            Programs = snapshot.Programs.Append(new PlanningProgram(2, ProgramCategory.A, RemainingMinutes: 59)).ToList(),
        });

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo(
            expected: "6@1:22:00-06:00 1=NOT_VISIBLE 2=TIME_CONSTRAINT 3=WEATHER 4=DEPENDENCY_UNMET 5=QUOTA_EXCEEDED 7=NO_FREE_TIME"
        );
    }

    [Test]
    public async Task Build_ReturnsEmptyPlan_WhenThereAreNoBlocks()
    {
        //Act
        NightPlanDraft draft = Build(Nights.Snapshot());

        //Assert
        await Assert.That(draft.Assignments).IsEmpty();
        await Assert.That(draft.Unscheduled).IsEmpty();
        await Assert.That(draft.PlanValue).IsEqualTo(0m);
    }

    [Test]
    public async Task Build_ReportsWeather_WhenSiteIsClosedAllNight()
    {
        //Arrange
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1), Nights.Block(2)) with
        {
            Weather = Enumerable.Range(0, Nights.Hours).Select(h => Nights.Hour(h, humidity: 90m)).ToList(),
        };

        //Act
        NightPlanDraft draft = Build(snapshot);

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo("1=WEATHER 2=WEATHER");
    }

    [Test]
    public async Task Build_StartsFromCurrentTime_WhenNightHasBegun()
    {
        //Arrange
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1)) with
        {
            Now = Nights.At(90),
        };

        //Act
        NightPlanDraft draft = Build(snapshot);

        //Assert
        await Assert.That(Describe(draft)).IsEqualTo("1@1:23:30-00:30");
    }

    [Test]
    [MethodDataSource(nameof(Strategies))]
    public void Build_FollowsAllRulesAndLeavesNoRoom_OnRandomNights(string strategy)
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            NightPlanDraft draft = Build(snapshot, strategy);
            HashSet<int> unscheduled = draft.Unscheduled.Select(u => u.BlockId).ToHashSet();
            bool complete = draft.Assignments.Count + unscheduled.Count == snapshot.Blocks.Count;
            bool full = snapshot.Blocks.Where(b => unscheduled.Contains(b.Id)).All(b => !PlanOracle.CanAdd(snapshot, b, draft.Assignments));
            return complete && full && PlanOracle.IsValid(snapshot, draft.Assignments);
        }, iter: 2_000);
    }

    [Test]
    [MethodDataSource(nameof(Strategies))]
    public void Build_DoesNotDependOnOrderOfData(string strategy)
    {
        //Act //Assert
        RandomNights.Snapshots.Sample(snapshot =>
        {
            PlanningSnapshot reversed = snapshot with
            {
                Telescopes = snapshot.Telescopes.Reverse().ToList(),
                Weather = snapshot.Weather.Reverse().ToList(),
                VisibilityWindows = snapshot.VisibilityWindows.Reverse().ToList(),
                Programs = snapshot.Programs.Reverse().ToList(),
                Blocks = snapshot.Blocks.Reverse().ToList(),
            };
            return Describe(Build(snapshot, strategy)) == Describe(Build(reversed, strategy));
        }, iter: 1_000);
    }

    [Test]
    public void Check_AgreesWithOracle_OnRandomPlans()
    {
        //Arrange
        Gen<(PlanningSnapshot Snapshot, int[] Starts, int[] Slots)> cases = Gen.Select(
            gen1: RandomNights.Snapshots,
            gen2: Gen.Int[0, 239].Array[3],
            gen3: Gen.Int[0, 2].Array[3]
        );

        //Act //Assert
        cases.Sample(c =>
        {
            NightConditions conditions = new(c.Snapshot);
            PlanState plan = new(conditions);
            foreach((int index, PlanningBlock block) in Placed())
            {
                plan.Add(Nights.Assignment(block, c.Starts[index], conditions.Slots[c.Slots[index]]));
            }
            List<DraftAssignment> assignments = plan.Assignments.Select(
                a => new DraftAssignment(a.Block.Id, a.Slot.TelescopeId, a.Slot.InstrumentId, conditions.TimeOf(a.Start), conditions.TimeOf(a.End))
            ).ToList();
            return RuleSet.Standard.Check(plan).Count == 0 == PlanOracle.IsValid(c.Snapshot, assignments);

            IEnumerable<(int Index, PlanningBlock Item)> Placed()
            {
                return c.Snapshot.Blocks.Take(c.Starts.Length).Index();
            }
        }, iter: 20_000);
    }

    [Test]
    [MethodDataSource(nameof(Strategies))]
    public async Task Build_FollowsAllRules_OnMediumData(string strategy)
    {
        //Arrange
        PlanningSnapshot snapshot = MediumNight.Snapshot(siteId: 1, nightsAhead: 40);

        //Act
        NightPlanDraft draft = Build(snapshot, strategy);

        //Assert
        await Assert.That(draft.Assignments.Count).IsGreaterThan(5);
        await Assert.That(draft.Unscheduled.Count).IsGreaterThan(5_000);
        await Assert.That(PlanOracle.IsValid(snapshot, draft.Assignments)).IsTrue();
    }
    #endregion
}