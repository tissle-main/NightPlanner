using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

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
        PlanningSnapshot snapshot = plan.Conditions.Snapshot;
        IEnumerable<(PlanningBlock Block, int PredecessorId)> edges = snapshot.Blocks.SelectMany(
            collectionSelector: b => b.Dependencies,
            resultSelector: static (PlanningBlock Block, int PredecessorId)(PlanningBlock block, PlanningDependency dependency) =>
            {
                return (block, dependency.PredecessorId);
            }
        );
        ILookup<int, PlanningBlock> dependents = edges.ToLookup(e => e.PredecessorId, e => e.Block);
        PriorityQueue<PlanningBlock, (int NegativeScore, int BlockId)> queue = new();
        foreach(PlanningBlock block in snapshot.Blocks)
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
            plan.Add(assignment);

            //A dependent block may have been tried before its predecessor was planned.
            foreach(PlanningBlock dependent in dependents[block.Id])
            {
                Enqueue(dependent);
            }
        }

        PlannedAssignment? FindPlacement(PlanningBlock block)
        {
            return plan.Find(block.Id) is null ? search.FindEarliest(block) : null;
        }

        void Enqueue(PlanningBlock block)
        {
            queue.Enqueue(block, (-plan.Conditions.ScoreOf(block), block.Id));
        }
    }
    #endregion
}