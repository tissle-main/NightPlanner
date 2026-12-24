using BenchmarkDotNet.Attributes;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class PlanDiffBenchmarks
{
    #region Static
    private static readonly DateTimeOffset Dusk = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);

    private static PlanVersionAssignment Place(int block, int minute)
    {
        return new PlanVersionAssignment(block, TelescopeId: 1, InstrumentId: 1, Dusk.AddMinutes(minute), Dusk.AddMinutes(minute + 5));
    }
    #endregion

    #region Instance
    private List<PlanVersionAssignment> from = [];
    private List<PlanVersionAssignment> to = [];

    [Params(50, 1_000, 10_000, 100_000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        //A tenth of the blocks is removed, a tenth is added, and every third one of the others is moved.
        int shift = Count / 10;
        this.from = Enumerable.Range(0, Count).Select(id => Place(id, id)).ToList();
        this.to = Enumerable.Range(shift, Count).Select(id => Place(id, id % 3 == 0 ? id + 1 : id)).ToList();
    }

    [Benchmark]
    public PlanDiff Between()
    {
        return PlanDiff.Between(this.from, this.to);
    }
    #endregion
}