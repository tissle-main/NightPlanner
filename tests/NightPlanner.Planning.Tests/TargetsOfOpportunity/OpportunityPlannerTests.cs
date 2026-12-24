using System.Globalization;
using CsCheck;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.TargetsOfOpportunity;

public sealed class OpportunityPlannerTests
{
    #region Static
    private static readonly Gen<(PublishedNight, PlanningBlock, PlanningBlock)> Cases = Gen.Select(
        gen1: RandomNights.Snapshots,
        gen2: Gen.Int[-30, 150],
        gen3: Opportunities.Blocks,
        gen4: Opportunities.Blocks
    ).Select(
        selector: static (PublishedNight, PlanningBlock, PlanningBlock)(
            PlanningSnapshot snapshot,
            int now,
            PlanningBlock first,
            PlanningBlock second
        ) =>
        {
            PlanningBlock renumbered = second with
            {
                Id = Opportunities.FirstId + 1,
            };
            return (Opportunities.BuildAndPublish(snapshot, now), first, renumbered);
        }
    );

    private static PlanningBlock Scheduled(int id, int duration, int waitingNights = 0, params PlanningDependency[] dependencies)
    {
        return Nights.Block(id, duration, dependencies: dependencies) with
        {
            Status = ObservationBlockStatus.Scheduled,
            SubmittedOn = new DateOnly(2026, 3, 14).AddDays(-waitingNights),
        };
    }
    private static DraftAssignment Place(PlanningBlock block, int start, int instrument = Nights.Imager, int telescope = Nights.Telescope)
    {
        return new DraftAssignment(block.Id, telescope, instrument, Nights.At(start), Nights.At(start + block.DurationMinutes));
    }
    private static PublishedNight Night(int now, params (PlanningBlock Block, int Start)[] planned)
    {
        PlanningSnapshot snapshot = Nights.Snapshot(planned.Select(p => p.Block).ToArray()) with
        {
            Now = Nights.At(now),
        };
        return new PublishedNight(snapshot, planned.Select(p => Place(p.Block, p.Start)).ToList());
    }
    private static string Time(DateTimeOffset time)
    {
        return time.ToString("HH:mm", CultureInfo.InvariantCulture);
    }
    private static string Describe(OpportunityOutcome outcome)
    {
        if(outcome.Placement is not OpportunityPlacement placement)
        {
            return string.Join(' ', outcome.Rejections.Select(r => $"{r.TelescopeId}:{r.Reason}"));
        }
        IEnumerable<string> displaced = placement.Displaced.Select(
            d => $"{d.Previous.BlockId}->{(d.Replacement is null ? "none" : Time(d.Replacement.Start))}"
        );
        DraftAssignment placed = placement.Assignment;
        return $"T{placed.TelescopeId} {Time(placed.Start)}-{Time(placed.End)} {string.Join(' ', displaced)}".TrimEnd();
    }
    private static OpportunityOutcome Plan(PublishedNight night, PlanningBlock block)
    {
        return OpportunityPlanner.Plan([night], block, CancellationToken.None);
    }
    private static bool IsCheapest(PublishedNight night, PlanningBlock block)
    {
        OpportunityPlacement? placement = Plan(night, block).Placement;
        (int ScoreMinutes, DateTimeOffset Start, int TelescopeId)? expected = OpportunityOracle.FindCheapest(night, block);
        if(placement is null)
        {
            return expected is null;
        }
        if(expected is not (int scoreMinutes, DateTimeOffset start, int telescopeId))
        {
            return false;
        }
        return (scoreMinutes / 60m, start, telescopeId) == (placement.DisplacedValue, placement.Assignment.Start, placement.Assignment.TelescopeId);
    }
    private static bool FollowsRules(PublishedNight night, PlanningBlock block, OpportunityPlacement placement)
    {
        PublishedNight changed = Opportunities.Apply(night, block, placement, night.Snapshot.Now);
        PlanningSnapshot unplanned = changed.Snapshot.WithoutPlan(changed.Assignments);
        IEnumerable<DraftAssignment> added = placement.Displaced.Select(d => d.Replacement).OfType<DraftAssignment>().Append(placement.Assignment);
        bool allowed = added.All(a => PlanOracle.IsAllowed(unplanned, a, changed.Assignments.Where(o => o != a).ToList()));
        PlanningSnapshot before = night.Snapshot with
        {
            Blocks = [..night.Snapshot.Blocks, block],
        };
        return allowed && NightPlanChecker.CheckChange(before, night.Assignments, changed.Assignments).Count == 0;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Plan_ChoosesCheapestInterval_ForSpecificationExample()
    {
        //Arrange: example 3. Scores are even numbers, so P3 and P4 are worth 25.3 and 30.7 instead of 25 and 30.
        PlanningBlock running = Scheduled(1, 60) with
        {
            Status = ObservationBlockStatus.InProgress,
        };
        PlanningBlock last = Scheduled(5, 60, waitingNights: 15);
        PlanningBlock cheap = Scheduled(4, 40, waitingNights: 8) with
        {
            ProgramId = 2,
        };
        (PlanningBlock, int)[] planned =
        [
            (running, 30),
            (Scheduled(2, 40), 90),
            (Scheduled(3, 20, waitingNights: 8), 130),
            (cheap, 160),
            (last, 200),
        ];
        PublishedNight night = Night(now: 70, planned);
        PlanningProgram second = new(2, Domain.Programs.ProgramCategory.C, RemainingMinutes: 600);
        night = night with
        {
            Snapshot = night.Snapshot with
            {
                Programs = [..night.Snapshot.Programs, second],
            },
        };

        //Act
        OpportunityOutcome outcome = Plan(night, Opportunities.Block(9, duration: 60, windowStart: 70, deadline: 240));
        string described = Describe(outcome);

        //Assert
        await Assert.That(described).IsEqualTo("T1 00:10-01:10 3->02:20 4->02:40");
        await Assert.That(outcome.Placement?.DisplacedValue).IsEqualTo(56m);
    }

    [Test]
    public async Task Plan_TakesEarliestStart_WhenValuesAreEqual()
    {
        //Arrange
        PublishedNight night = Night(now: 0, (Scheduled(1, 60), 0), (Scheduled(2, 60), 60), (Scheduled(3, 60), 120));

        //Act
        string described = Describe(Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 180)));

        //Assert
        await Assert.That(described).IsEqualTo("T1 22:00-23:00 1->01:00");
    }

    [Test]
    [Arguments(60, 120, "T1 23:00-00:00")]
    [Arguments(59, 120, "T1 23:00-00:00")]
    [Arguments(59, 119, "T1 22:59-23:59 1->01:00")]
    public async Task Plan_TreatsIntervalsAsHalfOpen(int windowStart, int deadline, string expected)
    {
        //Arrange: the block touches the free hour, and the duration may be equal to the window.
        PublishedNight night = Night(now: 0, (Scheduled(1, 60), 0), (Scheduled(2, 60), 120));

        //Act
        string described = Describe(Plan(night, Opportunities.Block(9, duration: 60, windowStart, deadline)));

        //Assert
        await Assert.That(described).IsEqualTo(expected);
    }

    [Test]
    [Arguments(ObservationBlockStatus.InProgress, 0)]
    [Arguments(ObservationBlockStatus.Scheduled, 1)]
    public async Task Plan_KeepsStartedBlocks(ObservationBlockStatus status, int now)
    {
        //Arrange: a scheduled block whose time has come counts as started.
        PlanningBlock started = Scheduled(1, 60) with
        {
            Status = status,
        };

        //Act
        string described = Describe(Plan(Night(now, (started, 0)), Opportunities.Block(9, duration: 30, windowStart: 0, deadline: 89)));

        //Assert
        await Assert.That(described).IsEqualTo($"1:{UnscheduledReasons.NoFreeTime}");
    }

    [Test]
    public async Task Plan_KeepsOtherTargetsOfOpportunity()
    {
        //Arrange
        PlanningBlock other = Opportunities.Block(1, duration: 60, windowStart: 0, deadline: 60) with
        {
            Status = ObservationBlockStatus.Scheduled,
        };
        PublishedNight night = Night(now: 0, (other, 0), (Scheduled(2, 60), 60));

        //Act
        string described = Describe(Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 180)));
        string rejected = Describe(Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 119)));

        //Assert
        await Assert.That(described).IsEqualTo("T1 00:00-01:00");
        await Assert.That(rejected).IsEqualTo($"1:{UnscheduledReasons.NoFreeTime}");
    }

    [Test]
    public async Task Plan_DisplacesDependentBlocks_AndCountsTheirValueOnce()
    {
        //Arrange: a diamond. Blocks 2, 3 and 4 depend on the first one, so displacing it costs as much as displacing all of them.
        PlanningDependency onFirst = new(1, LagMinutes: 0, PredecessorCompletedAt: null);
        PlanningDependency onSecond = onFirst with
        {
            PredecessorId = 2,
        };
        PlanningDependency onThird = onFirst with
        {
            PredecessorId = 3,
        };
        (PlanningBlock, int)[] planned =
        [
            (Scheduled(1, 60), 0),
            (Scheduled(2, 30, waitingNights: 0, onFirst), 60),
            (Scheduled(3, 30, waitingNights: 0, onFirst), 90),
            (Scheduled(4, 60, waitingNights: 0, onSecond, onThird), 120),
            (Scheduled(5, 60, waitingNights: 10), 180),
        ];
        PublishedNight night = Night(now: 0, planned);

        //Act
        OpportunityOutcome cheapest = Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 240));
        OpportunityOutcome forced = Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 60));
        string causes = string.Join(' ', forced.Placement!.Displaced.Select(d => $"{d.Previous.BlockId}:{d.Overlaps}"));

        //Assert
        await Assert.That(Describe(cheapest)).IsEqualTo("T1 00:00-01:00 4->02:00");
        await Assert.That(Describe(forced)).IsEqualTo("T1 22:00-23:00 1->23:00 2->00:00 3->00:30 4->02:00");
        await Assert.That(forced.Placement.DisplacedValue).IsEqualTo(180m);
        await Assert.That(causes).IsEqualTo("1:True 2:False 3:False 4:False");
    }

    [Test]
    public async Task Plan_LeavesBlockUnplaced_WhenNoFreeTimeIsLeft()
    {
        //Arrange: the night has 8 hours and all of them are taken.
        PublishedNight night = Night(now: 0, (Scheduled(1, 240), 0), (Scheduled(2, 180), 240), (Scheduled(3, 60), 420));

        //Act
        string described = Describe(Plan(night, Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 480)));

        //Assert
        await Assert.That(described).IsEqualTo("T1 05:00-06:00 3->none");
    }

    [Test]
    public async Task Plan_NeedsNoChangeOver_BesideTargetOfOpportunity()
    {
        //Arrange: 5 free minutes between blocks of the imager; the change of the instrument takes 15.
        PublishedNight night = Night(now: 0, (Scheduled(1, 60), 0), (Scheduled(2, 60), 65));

        //Act
        string described = Describe(Plan(night, Opportunities.Block(9, duration: 5, windowStart: 0, deadline: 480, "spectroscopy")));

        //Assert
        await Assert.That(described).IsEqualTo("T1 23:00-23:05");
    }

    [Test]
    public async Task Plan_PrefersSmallerTelescope_WhenValueAndStartAreEqual()
    {
        //Arrange
        PublishedNight night = Night(now: 0);
        PlanningTelescope first = night.Snapshot.Telescopes[0];
        PlanningTelescope second = new(2, ChangeOverMinutes: 0, SlewRateDegPerMin: 1d, SettleMinutes: 0, [new PlanningInstrument(3, ["imaging"])]);
        PublishedNight reversed = night with
        {
            Snapshot = night.Snapshot with
            {
                Telescopes = [second, first],
            },
        };

        //Act
        string described = Describe(Plan(reversed, Opportunities.Block(9, duration: 60, windowStart: 30, deadline: 480)));

        //Assert
        await Assert.That(described).IsEqualTo("T1 22:30-23:30");
    }

    [Test]
    public async Task Plan_PrefersNightWithSmallerLoss_ThenEarlierOne()
    {
        //Arrange: the first night is full, the two next ones are free.
        PublishedNight full = Night(now: 0, (Scheduled(1, 480), 0));
        PublishedNight[] nights = [full, After(2), After(1)];
        PlanningBlock block = Opportunities.Block(9, duration: 60, windowStart: 0, deadline: 3 * 1440);

        //Act
        OpportunityPlacement? placement = OpportunityPlanner.Plan(nights, block, CancellationToken.None).Placement;

        //Assert
        await Assert.That(placement?.Assignment.Start).IsEqualTo(Nights.Dusk.AddDays(1));
        await Assert.That(placement?.NightDate).IsEqualTo(new DateOnly(2026, 3, 15));
        await Assert.That(placement?.Displaced.Count).IsEqualTo(0);

        static PublishedNight After(int days)
        {
            PlanningSnapshot snapshot = Nights.Snapshot();
            DateTimeOffset dusk = Nights.Dusk.AddDays(days);
            PlanningSnapshot later = snapshot with
            {
                NightDate = snapshot.NightDate.AddDays(days),
                Night = new TimeInterval(dusk, dusk.AddHours(Nights.Hours)),
                Weather = Enumerable.Range(days * 24, Nights.Hours).Select(h => Nights.Hour(h)).ToList(),
                VisibilityWindows = [new VisibilityWindow(Nights.Target, nightId: 1, dusk, dusk.AddHours(Nights.Hours))],
            };
            return new PublishedNight(later, []);
        }
    }

    [Test]
    [Arguments("polarimetry", 1, 10, 0, 480, RejectionReasons.InstrumentUnavailable)]
    [Arguments("imaging", 2, 10, 0, 480, UnscheduledReasons.NotVisible)]
    [Arguments("imaging", 1, 10, 480, 540, UnscheduledReasons.TimeConstraint)]
    [Arguments("imaging", 1, 5, 0, 480, UnscheduledReasons.Weather)]
    public async Task Plan_GivesReasonForTelescope(
        string capability,
        int target,
        int maxCloudCover,
        int windowStart,
        int deadline,
        string expected
    )
    {
        //Arrange
        PlanningBlock block = Opportunities.Block(9, duration: 60, windowStart, deadline, capability) with
        {
            TargetId = target,
            MaxCloudCover = maxCloudCover,
        };

        //Act
        string described = Describe(Plan(Night(now: 0), block));

        //Assert
        await Assert.That(described).IsEqualTo($"1:{expected}");
    }

    [Test]
    public void Plan_FindsSameMinimum_AsMinuteByMinuteSearch()
    {
        //Act //Assert: the second request meets a plan that has a target of opportunity already.
        Cases.Sample(
            predicate: static bool(PublishedNight night, PlanningBlock first, PlanningBlock second) =>
            {
                if(!IsCheapest(night, first))
                {
                    return false;
                }
                OpportunityPlacement? placement = Plan(night, first).Placement;
                return placement is null || IsCheapest(Opportunities.Apply(night, first, placement, night.Snapshot.Now), second);
            },
            iter: 2_000
        );
    }

    [Test]
    public void Plan_FollowsRules()
    {
        //Act //Assert
        Cases.Sample(
            predicate: static bool(PublishedNight night, PlanningBlock first, PlanningBlock second) =>
            {
                OpportunityPlacement? placement = Plan(night, first).Placement;
                if(placement is null)
                {
                    return true;
                }
                PublishedNight changed = Opportunities.Apply(night, first, placement, night.Snapshot.Now);
                OpportunityPlacement? next = Plan(changed, second).Placement;
                return FollowsRules(night, first, placement) && (next is null || FollowsRules(changed, second, next));
            },
            iter: 2_000
        );
    }
    #endregion
}