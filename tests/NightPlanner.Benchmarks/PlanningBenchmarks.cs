using BenchmarkDotNet.Attributes;
using NightPlanner.Planning;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
public class PlanningBenchmarks
{
    #region Static
    public static IEnumerable<string> Strategies
    {
        get => PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    private PlanningSnapshot? snapshot;

    [Params(1, 2, 3)]
    public int SiteId { get; set; }

    [ParamsSource(nameof(Strategies))]
    public string Strategy { get; set; } = PlanningStrategies.Default;

    [GlobalSetup]
    public void Setup()
    {
        this.snapshot = MediumNight.Snapshot(SiteId, StrategyComparison.NightsAhead);
    }

    [Benchmark]
    public NightPlanDraft Build()
    {
        return NightPlanBuilder.Build(this.snapshot!, Strategy, optimizeOrder: false, CancellationToken.None);
    }
    #endregion
}