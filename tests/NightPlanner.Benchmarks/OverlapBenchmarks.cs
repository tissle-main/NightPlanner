using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class OverlapBenchmarks
{
    #region Static
    private const int Limit = 1000;
    #endregion

    #region Instance
    private ImportedAssignment[] assignments = [];

    [Params(1_000, 10_000, 100_000, 200_000)]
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
        //The search sorts in place, so every iteration needs the original order.
        ImportedAssignment[] copy = this.assignments.ToArray();
        return OverlapSearch.OnTelescopes(copy, Limit).Total + OverlapSearch.OfInstruments(copy, Limit).Total;
    }
    #endregion
}