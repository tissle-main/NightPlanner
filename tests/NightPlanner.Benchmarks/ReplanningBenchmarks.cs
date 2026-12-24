using BenchmarkDotNet.Attributes;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class ReplanningBenchmarks
{
    #region Static
    private const int CloudyHours = 3;

    private static PublishedNight Publish(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments)
    {
        HashSet<int> planned = assignments.Select(a => a.BlockId).ToHashSet();
        ILookup<int?, PlanningBlock> charged = snapshot.Blocks.Where(b => planned.Contains(b.Id)).ToLookup(b => b.ProgramId);
        PlanningSnapshot published = snapshot with
        {
            Blocks = snapshot.Blocks.Select(Schedule).ToList(),
            Programs = snapshot.Programs.Select(
                p => p with
                {
                    RemainingMinutes = p.RemainingMinutes - charged[p.Id].Sum(b => b.DurationMinutes),
                }
            ).ToList(),
        };
        return new PublishedNight(published, assignments);

        PlanningBlock Schedule(PlanningBlock block)
        {
            if(!planned.Contains(block.Id))
            {
                return block;
            }
            return block with
            {
                Status = ObservationBlockStatus.Scheduled,
            };
        }
    }
    #endregion

    #region Instance
    private PublishedNight? night;
    private PublishedNight? kept;

    [Params(1, 2, 3)]
    public int SiteId { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        //A published plan of a medium night; then the first hours become too cloudy for every block.
        PlanningSnapshot snapshot = MediumNight.Snapshot(SiteId, StrategyComparison.NightsAhead);
        IEnumerable<WeatherForecastHour> weather = snapshot.Weather.OrderBy(w => w.Start).Index().Select(
            w => new WeatherForecastHour(
                siteId: SiteId,
                start: w.Item.Start,
                cloudCover: w.Index < CloudyHours ? 100m : w.Item.CloudCover,
                seeing: w.Item.Seeing,
                humidity: w.Item.Humidity,
                windSpeed: w.Item.WindSpeed
            )
        );
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, PlanningStrategies.Default, optimizeOrder: false, CancellationToken.None);
        PlanningSnapshot cloudy = snapshot with
        {
            Weather = weather.ToList(),
        };
        this.night = Publish(cloudy, draft.Assignments);
        HashSet<int> removed = Remove().Removed.Select(r => r.Assignment.BlockId).ToHashSet();
        this.kept = Publish(this.night.Snapshot.WithoutPlan(draft.Assignments), draft.Assignments.Where(a => !removed.Contains(a.BlockId)).ToList());
    }

    [Benchmark]
    public NightRemoval Remove()
    {
        return NightReplanner.RemoveViolating(this.night!, RuleCodes.Weather, CancellationToken.None);
    }

    [Benchmark]
    public NightRefill Fill()
    {
        return NightReplanner.Fill(this.kept!, CancellationToken.None);
    }
    #endregion
}