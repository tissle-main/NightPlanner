using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Ordering;

/// <summary>Reduces the overhead of a plan by reordering observations and uses the freed time for more blocks.</summary>
/// <param name="thisRules">Rules of planning.</param>
/// <param name="thisPlan">Plan to optimize in place.</param>
/// <param name="thisSearch">Search for possible places in the plan.</param>
internal sealed class OrderOptimizer(RuleSet thisRules, PlanState thisPlan, PlacementSearch thisSearch)
{
    /// <summary>Largest number of repetitions, which bounds the time of the optimization.</summary>
    private const int MaxRounds = 10;

    /// <summary>Fills the freed time.</summary>
    private readonly GreedyFill fill = new(thisPlan, thisSearch);

    /// <summary>Returns the current value of the plan.</summary>
    /// <returns>The current value of the plan.</returns>
    private decimal PlanValue()
    {
        return thisPlan.Conditions.PlanValueOf(thisPlan.Assignments);
    }

    /// <summary>Adds the blocks that fit and tells whether there were any.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if a block was added; otherwise, <c>false</c>.</returns>
    private bool TryFill(CancellationToken cancellationToken)
    {
        int planned = thisPlan.Assignments.Count;
        this.fill.Run(cancellationToken);
        return thisPlan.Assignments.Count > planned;
    }

    /// <summary>Improves the order on every telescope until nothing changes.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    public void Reorder(CancellationToken cancellationToken)
    {
        //A new order on one telescope can give more freedom to another one: the blocks that depend on each other move apart.
        List<int> telescopeIds = thisPlan.Conditions.Snapshot.Telescopes.Select(t => t.Id).Order().ToList();
        bool improved = true;
        for(int round = 0; CanImprove(round); round++)
        {
            improved = false;
            foreach(int telescopeId in telescopeIds)
            {
                improved |= new TelescopeOrder(telescopeId, thisPlan, thisSearch, thisRules).Improve(cancellationToken);
            }
        }

        bool CanImprove(int round)
        {
            return improved && round < MaxRounds;
        }
    }

    /// <summary>Optimizes the plan in place and returns what has changed.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The overhead and value before and after the optimization.</returns>
    public OrderOptimization Run(CancellationToken cancellationToken)
    {
        int overheadBefore = PlanOverhead.MinutesOf(thisPlan, thisRules);
        decimal valueBefore = PlanValue();
        Reorder(cancellationToken);
        int overheadReordered = PlanOverhead.MinutesOf(thisPlan, thisRules);

        //The plan always ends with a fill, so no block fits into it any more.
        for(int round = 1; CanRepeat(round); round++)
        {
            Reorder(cancellationToken);
        }
        return new OrderOptimization(
            OverheadMinutesBefore: overheadBefore,
            OverheadMinutesReordered: overheadReordered,
            OverheadMinutesAfter: PlanOverhead.MinutesOf(thisPlan, thisRules),
            PlanValueBefore: valueBefore,
            PlanValueAfter: PlanValue()
        );

        bool CanRepeat(int round)
        {
            return TryFill(cancellationToken) && round < MaxRounds;
        }
    }
}