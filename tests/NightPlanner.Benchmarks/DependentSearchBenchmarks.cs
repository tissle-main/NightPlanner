using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.Dependencies;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class DependentSearchBenchmarks
{
    #region Static
    private static ILookup<int, int> ToDependents(IEnumerable<(int Dependent, int Predecessor)> edges)
    {
        return edges.ToLookup(e => e.Predecessor, e => e.Dependent);
    }
    private static IEnumerable<(int Dependent, int Predecessor)> DiamondEdges(int top)
    {
        return [(top + 1, top), (top + 2, top), (top + 3, top + 1), (top + 3, top + 2)];
    }
    #endregion

    #region Instance
    private (int Dependent, int Predecessor)[] chain = [];
    private (int Dependent, int Predecessor)[] diamonds = [];

    [Params(1_000, 10_000, 100_000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        //Both graphs have about Count blocks, all of them dependent on block 0.
        this.chain = Enumerable.Range(1, Count).Select(id => (id, id - 1)).ToArray();
        this.diamonds = Enumerable.Range(0, Count / 3).SelectMany(i => DiamondEdges(3 * i)).ToArray();
    }

    [Benchmark]
    public int Chain()
    {
        ILookup<int, int> dependents = ToDependents(this.chain);
        return DependentSearch.Find(0, id => dependents[id]).Count;
    }

    [Benchmark]
    public int Diamonds()
    {
        ILookup<int, int> dependents = ToDependents(this.diamonds);
        return DependentSearch.Find(0, id => dependents[id]).Count;
    }
    #endregion
}