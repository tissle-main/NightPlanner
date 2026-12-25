using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
public class ConfigurationBenchmarks
{
    #region Static
    private const int ManyTelescopes = 60;
    private const int ManyInstruments = 120;
    #endregion

    #region Instance
    private IReadOnlyList<PlanningSnapshot> sites = [];
    private IReadOnlyList<TelescopePorts> telescopes = [];
    private IReadOnlyList<ConfigurationPair> pairs = [];
    private IReadOnlyList<TelescopePorts> manyTelescopes = [];
    private IReadOnlyList<ConfigurationPair> manyPairs = [];

    [GlobalSetup]
    public void Setup()
    {
        (this.telescopes, this.sites) = MediumNight.PossibleConfigurations(StrategyComparison.NightsAhead);
        this.pairs = ConfigurationComparison.DemandOf(this.sites);
        (this.manyTelescopes, this.manyPairs) = ConfigurationComparison.CreateRandom(new Random(1), ManyTelescopes, ManyInstruments);
    }

    [Benchmark]
    public IReadOnlyList<ConfigurationPair> Demand()
    {
        return ConfigurationComparison.DemandOf(this.sites);
    }

    [Benchmark]
    public IReadOnlyList<ConfigurationPair> Greedy()
    {
        return GreedyConfiguration.Choose(this.telescopes, this.pairs);
    }

    [Benchmark]
    public IReadOnlyList<ConfigurationPair> Exact()
    {
        return ExactConfiguration.Choose(this.telescopes, this.pairs);
    }

    [Benchmark]
    public IReadOnlyList<ConfigurationPair> ExactOf120Instruments()
    {
        return ExactConfiguration.Choose(this.manyTelescopes, this.manyPairs);
    }
    #endregion
}