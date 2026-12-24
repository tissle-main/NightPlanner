using BenchmarkDotNet.Attributes;
using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
public class OrderBenchmarks
{
    #region Static
    public static IEnumerable<string> Strategies
    {
        get => PlanningStrategies.Names;
    }
    #endregion

    #region Instance
    private NightConditions? conditions;
    private IReadOnlyList<PlannedAssignment> planned = [];

    [Params(1, 2, 3)]
    public int SiteId { get; set; }

    [ParamsSource(nameof(Strategies))]
    public string Strategy { get; set; } = PlanningStrategies.Default;

    [GlobalSetup]
    public void Setup()
    {
        this.conditions = new NightConditions(MediumNight.Snapshot(SiteId, StrategyComparison.NightsAhead));
        PlanState plan = new(this.conditions);
        PlanningStrategies.All.Single(s => s.Name == Strategy).Fill(plan, new PlacementSearch(RuleSet.Standard, plan), CancellationToken.None);
        this.planned = plan.Assignments;
    }

    [Benchmark]
    public object Optimize()
    {
        //The search starts without the possible starts that the strategy has already found, so this is an upper estimate.
        PlanState plan = new(this.conditions!);
        foreach(PlannedAssignment assignment in this.planned)
        {
            plan.Add(assignment);
        }
        return new OrderOptimizer(RuleSet.Standard, plan, new PlacementSearch(RuleSet.Standard, plan)).Run(CancellationToken.None);
    }
    #endregion
}