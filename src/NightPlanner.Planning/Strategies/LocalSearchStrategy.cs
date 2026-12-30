using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

/// <summary>Improves a greedy plan by replacing less valuable blocks with more valuable ones.</summary>
internal sealed class LocalSearchStrategy : IPlanningStrategy
{
    #region Static
    /// <summary>Largest number of passes over the unplanned blocks.</summary>
    private const int MaxPasses = 20;

    /// <summary>Name of the strategy in the API.</summary>
    public const string StrategyName = "local-search";

    /// <summary>Returns the starts worth trying for a block.</summary>
    /// <param name="possible">Starts that the conditions of the night allow.</param>
    /// <param name="afterPredecessors">Starts that remain after the other rules, without the distance to other assignments.</param>
    /// <param name="separations">Starts that other assignments make impossible.</param>
    /// <returns>The starts worth trying for a block.</returns>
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

    /// <summary>Returns the possible replacements that make the plan more valuable.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="search">Search for possible places in the plan.</param>
    /// <returns>The possible replacements that make the plan more valuable.</returns>
    private static IEnumerable<Swap> FindSwaps(PlanningBlock block, PlanState plan, PlacementSearch search)
    {
        int value = plan.Conditions.ValueOf(block);
        foreach(SlotStarts possible in search.PossibleStarts(block))
        {
            IReadOnlyList<Separation> separations = search.SeparationsOf(block, possible.Slot);
            StartWindows afterPredecessors = search.RestrictAlone(block, possible.Slot, possible.Starts);
            foreach(int start in CandidateStarts(possible.Starts, afterPredecessors, separations))
            {
                List<PlannedAssignment> displaced = separations.Where(s => s.Forbidden.Contains(start)).Select(s => s.Other).Distinct().ToList();
                int displacedValue = displaced.Sum(d => plan.Conditions.ValueOf(d.Block));
                if(displacedValue < value)
                {
                    PlannedAssignment added = new(block, possible.Slot, start, start + block.DurationMinutes);
                    yield return new Swap(added, displaced, displacedValue);
                }
            }
        }
    }

    /// <summary>Applies the replacement when the rules allow it, otherwise leaves the plan unchanged.</summary>
    /// <param name="swap">Replacement to apply.</param>
    /// <param name="plan">Plan to improve in place.</param>
    /// <param name="search">Search for possible places in the plan.</param>
    /// <param name="fill">Greedy filling of the free time.</param>
    /// <returns><c>true</c> if the replacement was applied; otherwise, <c>false</c>.</returns>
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

    /// <summary>Tries every unplanned block once and tells whether the plan has improved.</summary>
    /// <param name="blocks">Blocks to try, in the order of trying.</param>
    /// <param name="plan">Plan to improve in place.</param>
    /// <param name="search">Search for possible places in the plan.</param>
    /// <param name="fill">Greedy filling of the free time.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the plan became more valuable; otherwise, <c>false</c>.</returns>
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
    /// <inheritdoc />
    public string Name
    {
        get => StrategyName;
    }

    /// <inheritdoc />
    public void Fill(PlanState plan, PlacementSearch search, CancellationToken cancellationToken)
    {
        GreedyFill fill = new(plan, search);
        List<PlanningBlock> blocks = plan.Conditions.Snapshot.Blocks.OrderByDescending(b => plan.Conditions.ValueOf(b)).ThenBy(b => b.Id).ToList();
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