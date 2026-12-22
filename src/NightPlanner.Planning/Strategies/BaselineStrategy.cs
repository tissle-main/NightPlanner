using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

internal sealed class BaselineStrategy : IPlanningStrategy
{
    #region Static
    public const string StrategyName = "baseline";
    #endregion

    #region IPlanningStrategy
    public string Name
    {
        get => StrategyName;
    }

    public void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken)
    {
        new GreedyFill(plan, search).Run(cancellationToken);
    }
    #endregion
}