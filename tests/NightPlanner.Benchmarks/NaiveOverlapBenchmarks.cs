using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using NightPlanner.Planning.ScheduleImports;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[SimpleJob(RunStrategy.Monitoring, launchCount: 1, warmupCount: 1, iterationCount: 3)]
public class NaiveOverlapBenchmarks
{
    #region Static
    private const int Limit = 1000;
    #endregion

    #region Instance
    private ImportedAssignment[] assignments = [];

    [Params(1_000, 10_000, 100_000)]
    public int Count { get; set; }

    [Params(ImportedSchedules.Random, ImportedSchedules.AllOverlap)]
    public string Schedule { get; set; } = ImportedSchedules.Random;

    [GlobalSetup]
    public void Setup()
    {
        this.assignments = ImportedSchedules.Create(Schedule, Count);
    }

    [Benchmark]
    public long Search()
    {
        return NaiveOverlapSearch.OnTelescopes(this.assignments, Limit).Total + NaiveOverlapSearch.OfInstruments(this.assignments, Limit).Total;
    }
    #endregion
}