using BenchmarkDotNet.Attributes;
using NightPlanner.Planning;
using NightPlanner.Planning.Availability;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class AvailabilityBenchmarks
{
    #region Static
    private const int MinDurationMinutes = 30;
    #endregion

    #region Instance
    private PublishedNight? night;
    private AvailabilityRequest? request;

    [Params(1, 2, 3)]
    public int SiteId { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        //All instruments of a medium night whose plan has been filled by the default strategy.
        PlanningSnapshot snapshot = MediumNight.Snapshot(SiteId, StrategyComparison.NightsAhead);
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, PlanningStrategies.Default, optimizeOrder: false, CancellationToken.None);
        this.night = new PublishedNight(snapshot with { Blocks = [] }, draft.Assignments);
        this.request = new AvailabilityRequest(
            From: snapshot.Night.Start,
            To: snapshot.Night.End,
            MinDurationMinutes: MinDurationMinutes,
            RequiredCapabilities: [],
            MaxCloudCover: null,
            MaxSeeing: null,
            TargetId: null
        );
    }

    [Benchmark]
    public IReadOnlyList<FreeInterval> Find()
    {
        return AvailabilitySearch.Find(this.night!, this.request!);
    }
    #endregion
}