using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 12)]
public class OpportunityBenchmarks
{
    #region Static
    private const int BlockMinutes = 10;
    #endregion

    #region Instance
    private PlanningBlock block = Nights.Block(1);
    private PlanState plan = Nights.Plan(Nights.Snapshot());
    private Dictionary<int, PlannedAssignment> movable = [];
    private StartWindows window = StartWindows.None;

    [Params(100, 1_000, 10_000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        //A telescope without free time: every block displaces others wherever it starts.
        Random random = new(42);
        PlanningBlock[] blocks = Enumerable.Range(1, Count).Select(id =>
        {
            return Nights.Block(id, BlockMinutes) with
            {
                SubmittedOn = new DateOnly(2026, 3, 14).AddDays(-random.Next(15)),
            };
        }).ToArray();
        PlannedAssignment[] assignments = blocks.Select(b => Nights.Assignment(b, b.Id * BlockMinutes)).ToArray();
        this.plan = Nights.Plan(Nights.Snapshot(blocks), assignments);
        this.movable = assignments.ToDictionary(a => a.Block.Id);
        this.block = Nights.Block(Count + 1) with
        {
            ProgramId = null,
        };
        this.window = StartWindows.Of([new StartRange(BlockMinutes, Count * BlockMinutes)]);
    }

    [Benchmark]
    public object? Sweep()
    {
        return new DisplacementSearch(RuleSet.Standard, this.plan, this.movable).FindCheapest(this.block, Nights.ImagerSlot, this.window);
    }

    [Benchmark]
    public object? Naive()
    {
        return NaiveDisplacementSearch.FindCheapest(this.block, Nights.ImagerSlot, this.window, this.plan);
    }
    #endregion
}