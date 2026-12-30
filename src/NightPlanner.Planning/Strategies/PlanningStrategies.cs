namespace NightPlanner.Planning.Strategies;

/// <summary>Available planning strategies.</summary>
public static class PlanningStrategies
{
    /// <summary>Name of the strategy used when none is chosen.</summary>
    public const string Default = BaselineStrategy.StrategyName;

    /// <summary>All the strategies.</summary>
    internal static IReadOnlyList<IPlanningStrategy> All { get; } = [new BaselineStrategy(), new LocalSearchStrategy()];

    /// <summary>Names of all the strategies.</summary>
    public static IReadOnlyList<string> Names { get; } = All.Select(s => s.Name).ToList();
}