using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Ordering;

internal sealed class OrderOptimizer(RuleSet thisRules, PlanState thisPlan, PlacementSearch thisSearch)
{
    private const int MaxRounds = 10;

    private readonly GreedyFill fill = new(thisPlan, thisSearch);

    private decimal PlanValue()
    {
        return thisPlan.Conditions.PlanValueOf(thisPlan.Assignments);
    }
    private bool TryFill(CancellationToken cancellationToken)
    {
        int planned = thisPlan.Assignments.Count;
        this.fill.Run(cancellationToken);
        return thisPlan.Assignments.Count > planned;
    }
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