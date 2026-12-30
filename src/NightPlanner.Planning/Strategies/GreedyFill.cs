using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

/// <summary>Fills the free time of a plan greedily.</summary>
/// <param name="thisPlan">Plan to fill in place.</param>
/// <param name="thisSearch">Search for possible places in the plan.</param>
internal sealed class GreedyFill(PlanState thisPlan, PlacementSearch thisSearch)
{
    #region Static
    /// <summary>Returns the direct dependents of each block.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <returns>The direct dependents of each block.</returns>
    private static ILookup<int, PlanningBlock> FindDependents(PlanningSnapshot snapshot)
    {
        IEnumerable<(PlanningBlock Block, int PredecessorId)> edges = snapshot.Blocks.SelectMany(
            collectionSelector: b => b.Dependencies,
            resultSelector: static (PlanningBlock Block, int PredecessorId)(PlanningBlock block, PlanningDependency dependency) =>
            {
                return (block, dependency.PredecessorId);
            }
        );
        return edges.ToLookup(e => e.PredecessorId, e => e.Block);
    }
    #endregion

    #region Instance
    /// <summary>Direct dependents of each block.</summary>
    private readonly ILookup<int, PlanningBlock> dependents = FindDependents(thisPlan.Conditions.Snapshot);

    /// <summary>Tells whether another block of the plan directly depends on this one.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns><c>true</c> if another block of the plan directly depends on this one; otherwise, <c>false</c>.</returns>
    public bool HasPlannedDependents(PlanningBlock block)
    {
        return this.dependents[block.Id].Any(d => thisPlan.Find(d.Id) is not null);
    }

    /// <summary>Adds blocks by decreasing score until none of them fits.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    public void Run(CancellationToken cancellationToken)
    {
        PriorityQueue<PlanningBlock, (int NegativeScore, int BlockId)> queue = new();
        foreach(PlanningBlock block in thisPlan.Conditions.Snapshot.Blocks)
        {
            Enqueue(block);
        }
        while(queue.TryDequeue(out PlanningBlock? block, out _))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(FindPlacement(block) is not PlannedAssignment assignment)
            {
                continue;
            }
            thisPlan.Add(assignment);

            //A dependent block may have been tried before its predecessor was planned.
            foreach(PlanningBlock dependent in this.dependents[block.Id])
            {
                Enqueue(dependent);
            }
        }

        PlannedAssignment? FindPlacement(PlanningBlock block)
        {
            return thisPlan.Find(block.Id) is null ? thisSearch.FindEarliest(block) : null;
        }

        void Enqueue(PlanningBlock block)
        {
            queue.Enqueue(block, (-thisPlan.Conditions.ScoreOf(block), block.Id));
        }
    }
    #endregion
}