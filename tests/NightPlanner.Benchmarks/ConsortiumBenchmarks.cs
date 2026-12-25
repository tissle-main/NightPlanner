using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
public class ConsortiumBenchmarks
{
    #region Static
    public static IEnumerable<string> Strategies
    {
        get => PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    private IReadOnlyList<SiteSnapshot> sites = [];

    [Params(1, 3)]
    public int Threads { get; set; }

    [Params(false, true)]
    public bool OptimizeOrder { get; set; }

    [ParamsSource(nameof(Strategies))]
    public string Strategy { get; set; } = PlanningStrategies.Default;

    [GlobalSetup]
    public void Setup()
    {
        this.sites = MediumNight.Consortium(StrategyComparison.NightsAhead);
    }

    [Benchmark]
    public Task<IReadOnlyList<SiteDraft>> Build()
    {
        return ConsortiumPlanner.BuildAsync(this.sites, Strategy, OptimizeOrder, Threads, CancellationToken.None);
    }
    #endregion
}