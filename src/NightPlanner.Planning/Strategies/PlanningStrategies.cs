namespace NightPlanner.Planning.Strategies;

public static class PlanningStrategies
{
    public const string Default = BaselineStrategy.StrategyName;

    internal static IReadOnlyList<IPlanningStrategy> All { get; } = [new BaselineStrategy()];
    public static IReadOnlyList<string> Names { get; } = All.Select(s => s.Name).ToList();
}