using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

internal sealed class LocalSearchStrategy : IPlanningStrategy
{
    #region Static
    private const int MaxPasses = 20;
    public const string StrategyName = "local-search";

    private static int ValueOf(PlanningBlock block, NightConditions conditions)
    {
        //Score-minutes instead of score-hours keep the comparison exact.
        return conditions.ScoreOf(block) * block.DurationMinutes;
    }
    private static SortedSet<int> CandidateStarts(StartWindows possible, StartWindows afterPredecessors, IReadOnlyList<Separation> separations)
    {
        //The set of displaced blocks changes only at the borders of the forbidden ranges, so the other starts add nothing.
        SortedSet<int> starts = [];
        foreach(StartRange range in possible.Ranges.Concat(afterPredecessors.Ranges))
        {
            starts.Add(range.First);
        }
        foreach(Separation separation in separations)
        {
            Include(separation.Forbidden.First - 1);
            Include(separation.Forbidden.Last + 1);
        }
        return starts;

        void Include(int start)
        {
            if(possible.Contains(start))
            {
                starts.Add(start);
            }
        }
    }
    private static IEnumerable<Swap> FindSwaps(PlanningBlock block, PlanState plan, PlacementSearch search)
    {
        int value = ValueOf(block, plan.Conditions);
        foreach(SlotStarts possible in search.PossibleStarts(block))
        {
            IReadOnlyList<Separation> separations = search.SeparationsOf(block, possible.Slot);
            StartWindows afterPredecessors = search.RestrictAlone(block, possible.Slot, possible.Starts);
            foreach(int start in CandidateStarts(possible.Starts, afterPredecessors, separations))
            {
                List<PlannedAssignment> displaced = separations.Where(s => s.Forbidden.Contains(start)).Select(s => s.Other).Distinct().ToList();
                int displacedValue = displaced.Sum(d => ValueOf(d.Block, plan.Conditions));
                if(displacedValue < value)
                {
                    PlannedAssignment added = new(block, possible.Slot, start, start + block.DurationMinutes);
                    yield return new Swap(added, displaced, displacedValue);
                }
            }
        }
    }
    private static bool TryApply(Swap swap, PlanState plan, PlacementSearch search, GreedyFill fill)
    {
        if(swap.Displaced.Any(d => fill.HasPlannedDependents(d.Block)))
        {
            return false;
        }
        foreach(PlannedAssignment displaced in swap.Displaced)
        {
            plan.Remove(displaced.Block.Id);
        }
        if(search.Fits(swap.Added))
        {
            plan.Add(swap.Added);
            return true;
        }
        foreach(PlannedAssignment displaced in swap.Displaced)
        {
            plan.Add(displaced);
        }
        return false;
    }
    private static bool Improve(
        IReadOnlyList<PlanningBlock> blocks,
        PlanState plan,
        PlacementSearch search,
        GreedyFill fill,
        CancellationToken cancellationToken
    )
    {
        bool improved = false;
        foreach(PlanningBlock block in blocks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(plan.Find(block.Id) is not null)
            {
                continue;
            }

            //The search is ordered by slot and start, and the sort is stable, so ties always resolve the same way.
            List<Swap> swaps = FindSwaps(block, plan, search).OrderBy(s => s.DisplacedValue).ThenBy(s => s.Added.Start).ToList();
            improved |= swaps.Exists(s => TryApply(s, plan, search, fill));
        }
        return improved;
    }
    #endregion

    #region IPlanningStrategy
    public string Name
    {
        get => StrategyName;
    }

    public void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken)
    {
        GreedyFill fill = new(plan, search);
        List<PlanningBlock> blocks = plan.Conditions.Snapshot.Blocks.OrderByDescending(b => ValueOf(b, plan.Conditions)).ThenBy(b => b.Id).ToList();
        fill.Run(cancellationToken);
        for(int pass = 0; pass < MaxPasses; pass++)
        {
            if(!Improve(blocks, plan, search, fill, cancellationToken))
            {
                break;
            }

            //A swap can leave gaps and free quota. The plan always ends with a fill, so no block fits into it any more.
            fill.Run(cancellationToken);
        }
    }
    #endregion
}