using System.Globalization;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Forecasting;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Forecasting;

public sealed class HorizonForecasterTests
{
    #region Static
    private const int WholeNight = Nights.Hours * 60;

    private static (List<ForecastNightPlan> Nights, ForecastSummary Summary) Run(ForecastInput input)
    {
        HorizonForecaster forecaster = new(input);
        List<ForecastNightPlan> nights = forecaster.Run(CancellationToken.None).ToList();
        return (nights, forecaster.Summarize());
    }
    private static ForecastInput Reverse(ForecastInput input)
    {
        return input with
        {
            Nights = input.Nights.Reverse().Select(n =>
            {
                return n with
                {
                    Snapshot = Reverse(n.Snapshot),
                };
            }).ToList(),
            Programs = input.Programs.Reverse().ToList(),
            Series = input.Series.Reverse().ToList(),
        };
    }
    private static PlanningSnapshot Reverse(PlanningSnapshot snapshot)
    {
        return snapshot with
        {
            Blocks = snapshot.Blocks.Reverse().ToList(),
            Programs = snapshot.Programs.Reverse().ToList(),
            Telescopes = snapshot.Telescopes.Reverse().ToList(),
        };
    }
    private static string DescribeAll(ForecastInput input)
    {
        (List<ForecastNightPlan> nights, ForecastSummary summary) = Run(input);
        IEnumerable<string> plans = nights.Select(
            n => string.Create(CultureInfo.InvariantCulture, $"{n.SiteId} {n.NightDate:O} {n.PlanValue} {string.Join(';', n.Added)}")
        );
        IEnumerable<string> programs = summary.Programs.Select(p => p.ToString());
        IEnumerable<string> risks = summary.AtRisk.Select(r => r.ToString());
        string totals = string.Create(CultureInfo.InvariantCulture, $"{summary.PlanValue} {summary.MaxShareDeviation}");
        return string.Join('\n', plans.Concat(programs).Concat(risks).Append(totals));
    }
    private static PlanningBlock Instance(int id, int firstDay, int lastDay)
    {
        return Nights.Block(id) with
        {
            SeriesId = 1,
            Nights = new NightRange(Horizons.FirstNight.AddDays(firstDay), Horizons.FirstNight.AddDays(lastDay)),
        };
    }
    public static IEnumerable<string> Strategies()
    {
        return PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Run_TreatsEarlierNightsAsCompleted_ForDependencies()
    {
        //Arrange: the predecessor takes the whole first night, and the lag takes an hour of the second one.
        PlanningBlock predecessor = Nights.Block(1, duration: WholeNight);
        PlanningBlock dependent = Nights.Block(2, dependencies: new PlanningDependency(1, LagMinutes: (16 * 60) + 60, PredecessorCompletedAt: null));
        PlanningBlock[] blocks = [predecessor, dependent];

        //Act
        (List<ForecastNightPlan> nights, _) = Run(Horizons.Input([Horizons.Night(0, blocks), Horizons.Night(1, blocks)]));

        //Assert
        await Assert.That(Horizons.Describe(nights)).IsEqualTo("0:1 1:2");
        await Assert.That(nights[1].Added[0].Start).IsEqualTo(Horizons.At(1, 60));
    }

    [Test]
    public async Task Run_ChargesQuotaOfEarlierNights()
    {
        //Arrange
        PlanningBlock[] blocks = [Nights.Block(1, duration: WholeNight), Nights.Block(2, duration: WholeNight)];
        ForecastNight[] nights = [Horizons.Night(0, blocks), Horizons.Night(1, blocks)];
        ForecastNight[] limited = nights.Select(n => n with
        {
            Snapshot = n.Snapshot with
            {
                Programs = [new PlanningProgram(Nights.Program, ProgramCategory.B, RemainingMinutes: (2 * WholeNight) - 1)],
            },
        }).ToArray();

        //Act
        (List<ForecastNightPlan> enough, ForecastSummary summary) = Run(Horizons.Input(nights));
        (List<ForecastNightPlan> exhausted, ForecastSummary partial) = Run(Horizons.Input(limited));

        //Assert
        await Assert.That(Horizons.Describe(enough)).IsEqualTo("0:1 1:2");
        await Assert.That(summary.Programs[0].CompletionPercent).IsEqualTo(100m);
        await Assert.That(Horizons.Describe(exhausted)).IsEqualTo("0:1");
        await Assert.That(partial.Programs[0].CompletionPercent).IsEqualTo(50m);
        await Assert.That(partial.Programs[1].CompletionPercent).IsNull();
    }

    [Test]
    public async Task Run_StopsSeries_AsInSpecificationExample()
    {
        //Arrange: example 8 with the first night on 14.03. The nights 16-21.03 have no forecast, so two instances cannot be observed.
        PlanningBlock[] blocks = [Instance(1, -1, 1), Instance(2, 2, 4), Instance(3, 5, 7), Instance(4, 8, 10)];
        List<ForecastNight> nights = Enumerable.Range(0, 11).Select(d => Horizons.Night(d, blocks, clear: d is < 2 or > 7)).ToList();

        //Act
        (List<ForecastNightPlan> plans, ForecastSummary summary) = Run(
            input: Horizons.Input(nights, series: new ForecastSeries(1, InstanceCount: 4, MissedCount: 0))
        );
        string atRisk = string.Join(' ', summary.AtRisk.Select(r => r.BlockId));

        //Assert
        await Assert.That(Horizons.Describe(plans)).IsEqualTo("0:1");
        await Assert.That(atRisk).IsEqualTo("2 3 4");
    }

    [Test]
    public async Task Run_KeepsSeries_WhenMissedInstancesAreAllowed()
    {
        //Arrange
        PlanningBlock[] blocks = [Instance(1, -1, 1), Instance(2, 2, 4), Instance(3, 5, 7), Instance(4, 8, 10)];
        List<ForecastNight> nights = Enumerable.Range(0, 11).Select(d => Horizons.Night(d, blocks, clear: d is < 2 or > 4)).ToList();

        //Act
        (List<ForecastNightPlan> plans, _) = Run(Horizons.Input(nights, series: new ForecastSeries(1, InstanceCount: 4, MissedCount: 0)));

        //Assert
        await Assert.That(Horizons.Describe(plans)).IsEqualTo("0:1 5:3 8:4");
    }

    [Test]
    public async Task Run_GivesTimeToLaggingProgram_OnlyWithFairness()
    {
        //Arrange: the blocks of the first program have waited longer, so their score is higher by 20.
        PlanningBlock Waiting(int id)
        {
            return Nights.Block(id, duration: WholeNight) with
            {
                SubmittedOn = Horizons.FirstNight.AddDays(-10),
            };
        }
        PlanningBlock[] blocks = [Waiting(1), Waiting(2), Nights.Block(3, duration: WholeNight, program: Horizons.OtherProgram)];
        ForecastNight[] nights = [Horizons.Night(0, blocks), Horizons.Night(1, blocks)];

        //Act
        (List<ForecastNightPlan> plain, ForecastSummary plainSummary) = Run(Horizons.Input(nights, fairness: false));
        (List<ForecastNightPlan> fair, ForecastSummary fairSummary) = Run(Horizons.Input(nights, fairness: true));

        //Assert: the value is counted by the base score, 80 and 82 against 80 and 62 for eight hours.
        await Assert.That(Horizons.Describe(plain)).IsEqualTo("0:1 1:2");
        await Assert.That((plainSummary.PlanValue, plainSummary.MaxShareDeviation)).IsEqualTo((8m * (80 + 82), 0.5m));
        await Assert.That(Horizons.Describe(fair)).IsEqualTo("0:1 1:3");
        await Assert.That((fairSummary.PlanValue, fairSummary.MaxShareDeviation)).IsEqualTo((8m * (80 + 62), 0m));
    }

    [Test]
    public async Task Run_KeepsPublishedPlanAndFillsItsFreeTime()
    {
        //Arrange
        PlanningBlock scheduled = Nights.Block(1) with
        {
            Status = ObservationBlockStatus.Scheduled,
        };
        PlanningBlock[] blocks = [scheduled, Nights.Block(2, duration: WholeNight - 60), Nights.Block(3, duration: WholeNight)];
        DraftAssignment published = new(1, Nights.Telescope, Nights.Imager, Horizons.At(0, 0), Horizons.At(0, 60));

        //Act
        (List<ForecastNightPlan> plans, ForecastSummary summary) = Run(Horizons.Input([Horizons.Night(0, blocks, [published])]));
        ProgramForecast program = summary.Programs[0];

        //Assert
        await Assert.That(Horizons.Describe(plans)).IsEqualTo("0:2");
        await Assert.That(plans[0].Published!.Single()).IsEqualTo(published);
        await Assert.That((program.PublishedMinutes, program.PlannedMinutes)).IsEqualTo((60, WholeNight - 60));
        await Assert.That(program.PendingDemandMinutes).IsEqualTo((2 * WholeNight) - 60);
    }

    [Test]
    public async Task Summarize_ReportsTimeCriticalBlocks_ThatEndWithinHorizon()
    {
        //Arrange: nothing can be planned, because there is no forecast of the weather.
        PlanningBlock Critical(int id, DateTimeOffset latest)
        {
            return Nights.Block(id) with
            {
                EarliestStart = latest.AddHours(-1),
                LatestStart = latest,
            };
        }
        PlanningBlock[] blocks =
        [
            Nights.Block(1),
            Critical(2, Horizons.At(0, 60)),
            Critical(3, Horizons.At(0, 12 * 60)),
            Critical(4, Horizons.At(1, WholeNight)),
            Critical(5, Horizons.At(1, WholeNight + 1)),
            Critical(6, Horizons.At(-1, 0)),
            Instance(7, 0, 1),
            Instance(8, 1, 2),
        ];
        ForecastNight[] nights = [Horizons.Night(0, blocks, clear: false), Horizons.Night(1, blocks, clear: false)];

        //Act
        (_, ForecastSummary summary) = Run(Horizons.Input(nights, series: new ForecastSeries(1, InstanceCount: 2, MissedCount: 0)));
        string atRisk = string.Join(' ', summary.AtRisk.Select(r => r.BlockId));

        //Assert
        await Assert.That(atRisk).IsEqualTo("2 3 4 7");
    }

    [Test]
    public async Task Run_StopsAtNextNight_WhenCancelled()
    {
        //Arrange
        using CancellationTokenSource source = new();
        PlanningBlock[] blocks = [Nights.Block(1)];
        HorizonForecaster forecaster = new(Horizons.Input([Horizons.Night(0, blocks), Horizons.Night(1, blocks)]));
        using IEnumerator<ForecastNightPlan> nights = forecaster.Run(source.Token).GetEnumerator();

        //Act
        nights.MoveNext();
        await source.CancelAsync();

        //Assert
        Assert.Throws<OperationCanceledException>(void() =>
        {
            nights.MoveNext();
        });
    }

    [Test]
    [MethodDataSource(nameof(Strategies))]
    public async Task Run_IsDeterministic_OnMediumData(string strategy)
    {
        //Arrange
        ForecastInput input = MediumNight.Horizon(firstNight: 28, nights: 4, fairness: true, strategy);

        //Act
        string first = DescribeAll(input);
        string second = DescribeAll(Reverse(input));

        //Assert
        await Assert.That(second).IsEqualTo(first);
    }

    [Test]
    public async Task Run_KeepsLimitsAcrossNights_OnMediumData()
    {
        //Arrange
        //The first three nights have published plans.
        ForecastInput input = MediumNight.Horizon(firstNight: 27, nights: 30, fairness: true);
        Dictionary<int, PlanningBlock> blocks = input.Nights.SelectMany(n => n.Snapshot.Blocks).DistinctBy(b => b.Id).ToDictionary(b => b.Id);
        Dictionary<int, int> remaining = input.Nights[0].Snapshot.Programs.ToDictionary(p => p.Id, p => p.RemainingMinutes);

        //Act
        (List<ForecastNightPlan> nights, ForecastSummary summary) = Run(input);
        List<DraftAssignment> added = nights.SelectMany(n => n.Added).ToList();
        List<DraftAssignment> all = nights.SelectMany(n => n.Published ?? []).Concat(added).ToList();
        Dictionary<int, DateTimeOffset> ends = all.ToDictionary(a => a.BlockId, a => a.End);
        List<(PlanningBlock Block, DateOnly Night)> instances = nights.SelectMany(
            n => n.Added.Select(a => (Block: blocks[a.BlockId], n.NightDate))
        ).Where(a => a.Block.Nights is not null).ToList();
        bool followsPredecessors = added.All(a =>
        {
            return blocks[a.BlockId].Dependencies.All(d =>
            {
                DateTimeOffset completed = d.PredecessorCompletedAt ?? ends.GetValueOrDefault(d.PredecessorId, DateTimeOffset.MaxValue.AddYears(-1));
                return completed.AddMinutes(d.LagMinutes) <= a.Start;
            });
        });

        //Assert
        await Assert.That(nights.Count).IsEqualTo(90);
        await Assert.That(added.Count).IsGreaterThan(500);
        await Assert.That(summary.Programs.All(p => p.PlannedMinutes <= remaining[p.ProgramId])).IsTrue();
        await Assert.That(instances.Count).IsGreaterThan(20);
        await Assert.That(instances.All(i => i.Block.Nights!.Contains(i.Night))).IsTrue();
        await Assert.That(followsPredecessors).IsTrue();
    }
    #endregion
}