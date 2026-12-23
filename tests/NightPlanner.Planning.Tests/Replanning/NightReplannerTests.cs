using System.Globalization;
using CsCheck;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Replanning;

public sealed class NightReplannerTests
{
    #region Static
    private static PlanningBlock Scheduled(int id, int duration = 60, decimal maxCloudCover = 30m, params PlanningDependency[] dependencies)
    {
        return Nights.Block(id, duration, dependencies: dependencies) with
        {
            Status = ObservationBlockStatus.Scheduled,
            MaxCloudCover = maxCloudCover,
        };
    }
    private static PlanningBlock Opportunity(int id, int duration, int windowStart, int deadline)
    {
        return Opportunities.Block(id, duration, windowStart, deadline) with
        {
            Status = ObservationBlockStatus.Scheduled,
        };
    }
    private static DraftAssignment Place(PlanningBlock block, int start, int instrument = Nights.Imager)
    {
        return new DraftAssignment(block.Id, Nights.Telescope, instrument, Nights.At(start), Nights.At(start + block.DurationMinutes));
    }
    private static PublishedNight Night(int now, int[] cloudyHours, params (PlanningBlock Block, int Start)[] planned)
    {
        PlanningSnapshot snapshot = Nights.Snapshot(planned.Select(p => p.Block).ToArray()) with
        {
            Now = Nights.At(now),
            Weather = Enumerable.Range(0, Nights.Hours).Select(h => Nights.Hour(h, cloudyHours.Contains(h) ? 70m : 10m)).ToList(),
        };
        return new PublishedNight(snapshot, planned.Select(p => Place(p.Block, p.Start)).ToList());
    }
    private static string Describe(NightRemoval removal)
    {
        return string.Join(' ', removal.Removed.Select(r => $"{r.Assignment.BlockId}:{r.Rule}"));
    }
    private static string Describe(NightRefill refill)
    {
        return string.Join(' ', refill.Added.Select(a => $"{a.BlockId}@{a.Start.ToString("HH:mm", CultureInfo.InvariantCulture)}"));
    }
    private static string Replan(PublishedNight night)
    {
        NightRemoval removal = Replannings.Remove(night);
        NightRefill refill = Replannings.Fill(Replannings.Without(night, removal));
        return $"-{Describe(removal)} +{Describe(refill)}";
    }
    private static PublishedNight Reversed(PublishedNight night)
    {
        PlanningSnapshot snapshot = night.Snapshot;
        PlanningSnapshot reversed = snapshot with
        {
            Telescopes = snapshot.Telescopes.Reverse().ToList(),
            Weather = snapshot.Weather.Reverse().ToList(),
            VisibilityWindows = snapshot.VisibilityWindows.Reverse().ToList(),
            Programs = snapshot.Programs.Reverse().ToList(),
            Blocks = snapshot.Blocks.Reverse().ToList(),
        };
        return new PublishedNight(reversed, night.Assignments.Reverse().ToList());
    }
    private static bool IgnoresOrderOfInput(PublishedNight night)
    {
        return Replan(night) == Replan(Reversed(night));
    }
    private static bool RemovesExactlyWhatWeatherForbids(PublishedNight night)
    {
        Dictionary<int, string> removed = Replannings.Remove(night).Removed.ToDictionary(r => r.Assignment.BlockId, r => r.Rule);
        Dictionary<int, PlanningBlock> blocks = night.Snapshot.Blocks.ToDictionary(b => b.Id);
        bool weather = night.Assignments.All(a =>
        {
            bool movable = blocks[a.BlockId].Status == ObservationBlockStatus.Scheduled && a.Start >= night.Snapshot.Now;
            bool forbidden = movable && !PlanOracle.HasWeather(night.Snapshot, a);
            bool removedByWeather = removed.GetValueOrDefault(a.BlockId) == "I4";
            return forbidden == removedByWeather && (movable || !removed.ContainsKey(a.BlockId));
        });
        return weather && (removed.Count == 0 || removed.ContainsValue("I4"));
    }
    private static bool FollowsRules(PublishedNight night)
    {
        PublishedNight kept = Replannings.Without(night, Replannings.Remove(night));
        List<DraftAssignment> changed = [..kept.Assignments, ..Replannings.Fill(kept).Added];
        PlanningSnapshot unplanned = night.Snapshot.WithoutPlan(night.Assignments);
        bool allowed = changed.Except(kept.Assignments).All(a => PlanOracle.IsAllowed(unplanned, a, changed.Where(o => o != a).ToList()));
        return allowed && NightPlanChecker.CheckChange(night.Snapshot, night.Assignments, changed).Count == 0;
    }
    private static bool LeavesNoFreeTime(PublishedNight night)
    {
        PublishedNight kept = Replannings.Without(night, Replannings.Remove(night));
        List<DraftAssignment> changed = [..kept.Assignments, ..Replannings.Fill(kept).Added];
        PlanningSnapshot unplanned = night.Snapshot.WithoutPlan(night.Assignments);
        HashSet<int> planned = changed.Select(a => a.BlockId).ToHashSet();
        return unplanned.Blocks.Where(b => !planned.Contains(b.Id)).All(b => !PlanOracle.CanAdd(unplanned, b, changed));
    }
    #endregion

    #region Instance
    [Test]
    public async Task Remove_TakesOnlyBlocksThatOverlapWorseHour_ForSpecificationExample()
    {
        //Arrange: example 4, the hour 01:00-02:00 becomes cloudy.
        PublishedNight night = Night(
            now: 0,
            cloudyHours: [3],
            (Scheduled(1, 45, maxCloudCover: 30m), 150),
            (Scheduled(2, 30, maxCloudCover: 80m), 200),
            (Scheduled(3, 45, maxCloudCover: 50m), 240)
        );

        //Act
        NightRemoval removal = Replannings.Remove(night);

        //Assert
        await Assert.That(Describe(removal)).IsEqualTo("1:I4");
        await Assert.That(removal.PlanValueBefore).IsEqualTo(60m * 120 / 60);
    }

    [Test]
    public async Task Replan_PlacesRemovedAndWaitingBlocks_InFreeTime()
    {
        //Arrange
        PublishedNight night = Night(now: 0, cloudyHours: [0], (Scheduled(1), 0), (Scheduled(2), 60));
        PublishedNight waiting = night with
        {
            Snapshot = night.Snapshot with
            {
                Blocks = [..night.Snapshot.Blocks, Nights.Block(3, 30)],
            },
        };

        //Act
        string result = Replan(waiting);

        //Assert
        await Assert.That(result).IsEqualTo("-1:I4 +1@00:00 3@01:00");
    }

    [Test]
    public async Task Fill_UsesFreeTimeOnlyFromNow()
    {
        //Arrange
        PublishedNight night = Night(now: 130, cloudyHours: []);
        PublishedNight waiting = night with
        {
            Snapshot = night.Snapshot with
            {
                Blocks = [Nights.Block(1)],
            },
        };

        //Act
        NightRefill refill = Replannings.Fill(waiting);

        //Assert
        await Assert.That(Describe(refill)).IsEqualTo("1@00:10");
        await Assert.That(refill.PlanValueAfter).IsEqualTo(60m);
    }

    [Test]
    [Arguments(ObservationBlockStatus.InProgress, 60, 0)]
    [Arguments(ObservationBlockStatus.InProgress, 60, 60)]
    [Arguments(ObservationBlockStatus.Completed, 0, 90)]
    [Arguments(ObservationBlockStatus.Scheduled, 60, 61)]
    public async Task Remove_KeepsBlocksThatHaveStarted(ObservationBlockStatus status, int start, int now)
    {
        //Arrange
        PlanningBlock block = Scheduled(1) with
        {
            Status = status,
        };

        //Act
        NightRemoval removal = Replannings.Remove(Night(now, cloudyHours: [0, 1], (block, start)));

        //Assert
        await Assert.That(removal.Removed).IsEmpty();
    }

    [Test]
    public async Task Remove_TakesBlockThatStartsNow()
    {
        //Act
        NightRemoval removal = Replannings.Remove(Night(now: 60, cloudyHours: [1], (Scheduled(1), 60)));

        //Assert
        await Assert.That(Describe(removal)).IsEqualTo("1:I4");
    }

    [Test]
    public async Task Remove_TakesWholeChainOfDependents()
    {
        //Arrange
        PublishedNight night = Night(
            now: 0,
            cloudyHours: [0],
            (Scheduled(1), 0),
            (Scheduled(2, dependencies: new PlanningDependency(1, LagMinutes: 0, PredecessorCompletedAt: null)), 60),
            (Scheduled(3, dependencies: new PlanningDependency(2, LagMinutes: 0, PredecessorCompletedAt: null)), 120),
            (Scheduled(4), 180)
        );

        //Act
        string result = Replan(night);

        //Assert
        await Assert.That(result).IsEqualTo("-1:I4 2:I8 3:I8 +1@23:00 2@00:00 3@02:00");
    }

    [Test]
    public async Task Remove_KeepsDependent_WhenPredecessorIsCompleted()
    {
        //Arrange
        PlanningDependency completed = new(1, LagMinutes: 0, Nights.At(-60));

        //Act
        NightRemoval removal = Replannings.Remove(Night(now: 0, cloudyHours: [0], (Scheduled(1), 0), (Scheduled(2, dependencies: completed), 60)));

        //Assert
        await Assert.That(Describe(removal)).IsEqualTo("1:I4");
    }

    [Test]
    public async Task Replan_PlacesRemovedTargetOfOpportunityBeforeOtherBlocks()
    {
        //Arrange: only one hour is left for both blocks.
        PublishedNight night = Night(now: 0, cloudyHours: [0, 2, 3, 4, 5, 6, 7], (Opportunity(1, duration: 60, windowStart: 0, deadline: 240), 0));
        PublishedNight waiting = night with
        {
            Snapshot = night.Snapshot with
            {
                Blocks = [Nights.Block(2), ..night.Snapshot.Blocks],
            },
        };

        //Act
        string result = Replan(waiting);

        //Assert
        await Assert.That(result).IsEqualTo("-1:I4 +1@23:00");
    }

    [Test]
    public async Task Remove_TakesLaterNeighbour_WhenRemovedTargetLeavesNoTimeForChangeOver()
    {
        //Arrange: without the target of opportunity 10 minutes are left between two instruments, 15 are needed.
        PlanningBlock spectrum = Nights.Block(3, 50, capability: "spectroscopy") with
        {
            Status = ObservationBlockStatus.Scheduled,
            MaxCloudCover = 80m,
        };
        PlanningBlock image = Scheduled(1, 60, maxCloudCover: 80m);
        PlanningBlock target = Opportunity(2, duration: 10, windowStart: 60, deadline: 70);
        PublishedNight night = Night(now: 0, cloudyHours: [1], (image, 0), (target, 60));
        PublishedNight withSpectrum = new(
            Snapshot: night.Snapshot with
            {
                Blocks = [..night.Snapshot.Blocks, spectrum],
            },
            Assignments: [..night.Assignments, Place(spectrum, 70, Nights.Spectrograph)]
        );

        //Act
        string result = Replan(withSpectrum);

        //Assert
        await Assert.That(result).IsEqualTo("-2:I4 3:I7 +3@23:15");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Replan_LeavesEmptyPlan_WhenSiteIsClosedOrForecastIsMissing(bool closed)
    {
        //Arrange
        PublishedNight night = Night(now: 0, cloudyHours: [], (Scheduled(1), 0), (Scheduled(2), 60));
        WeatherForecastHour[] humid = Enumerable.Range(0, Nights.Hours).Select(h => Nights.Hour(h, humidity: 86m)).ToArray();
        WeatherForecastHour[] weather = closed ? humid : [];
        PublishedNight changed = night with
        {
            Snapshot = night.Snapshot with
            {
                Weather = weather,
            },
        };

        //Act
        string result = Replan(changed);

        //Assert
        await Assert.That(result).IsEqualTo("-1:I4 2:I4 +");
    }

    [Test]
    public void Remove_TakesExactlyWhatWeatherForbids_ForRandomNights()
    {
        Replannings.Nights.Sample(RemovesExactlyWhatWeatherForbids, iter: 2_000);
    }

    [Test]
    public void Replan_FollowsRules_ForRandomNights()
    {
        Replannings.Nights.Sample(FollowsRules, iter: 2_000);
    }

    [Test]
    public void Replan_LeavesNoTimeForWaitingBlocks_ForRandomNights()
    {
        Replannings.Nights.Sample(LeavesNoFreeTime, iter: 300);
    }

    [Test]
    public void Replan_DoesNotDependOnOrderOfInput()
    {
        Replannings.Nights.Sample(IgnoresOrderOfInput, iter: 1_000);
    }
    #endregion
}