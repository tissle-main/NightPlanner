using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

internal sealed class GreedyFill(PlanState thisPlan, PlacementSearch thisSearch)
{
    #region Static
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
    private readonly ILookup<int, PlanningBlock> dependents = FindDependents(thisPlan.Conditions.Snapshot);

    public bool HasPlannedDependents(PlanningBlock block)
    {
        return this.dependents[block.Id].Any(d => thisPlan.Find(d.Id) is not null);
    }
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