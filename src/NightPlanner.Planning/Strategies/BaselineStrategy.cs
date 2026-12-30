using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

/// <summary>Greedy strategy: takes blocks by decreasing score and gives each the earliest possible place.</summary>
internal sealed class BaselineStrategy : IPlanningStrategy
{
    #region Static
    /// <summary>Name of the strategy in the API.</summary>
    public const string StrategyName = "baseline";
    #endregion

    #region IPlanningStrategy
    /// <inheritdoc />
    public string Name
    {
        get => StrategyName;
    }

    /// <inheritdoc />
    public void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken)
    {
        new GreedyFill(plan, search).Run(cancellationToken);
    }
    #endregion
}