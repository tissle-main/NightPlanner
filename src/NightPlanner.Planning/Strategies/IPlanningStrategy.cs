using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

internal interface IPlanningStrategy
{
    public abstract string Name { get; }

    public abstract void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken);
}