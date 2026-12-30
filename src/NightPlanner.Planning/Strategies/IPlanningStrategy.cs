using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

/// <summary>Way to choose which blocks get into a plan and where.</summary>
internal interface IPlanningStrategy
{
    /// <summary>Name of the strategy in the API.</summary>
    public abstract string Name { get; }

    /// <summary>Adds assignments to the plan without breaking the rules.</summary>
    /// <param name="plan">Plan to fill in place.</param>
    /// <param name="search">Search for possible places in the plan.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    public abstract void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken);
}