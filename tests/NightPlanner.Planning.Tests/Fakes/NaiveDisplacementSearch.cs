using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class NaiveDisplacementSearch
{
    public static Displacement? FindCheapest(PlanningBlock block, InstrumentSlot slot, StartWindows possible, PlanState plan)
    {
        //Every candidate start looks through every assignment, all of them can be displaced and none depends on another: O(n^2).
        IReadOnlyList<Separation> separations = RuleSet.Standard.SeparationsOf(block, slot, plan);
        IEnumerable<int> starts = possible.Ranges.Select(r => r.First).Concat(separations.Select(s => s.Forbidden.Last + 1));
        Displacement? best = null;
        foreach(int start in starts.Where(possible.Contains).Distinct().Order())
        {
            long cost = separations.Where(s => s.Forbidden.Contains(start)).Sum(s => (long)plan.Conditions.ValueOf(s.Other.Block));
            if(IsCheaper(cost))
            {
                best = new Displacement(slot, start, cost);
            }
        }
        return best;

        bool IsCheaper(long cost)
        {
            return best is null || cost < best.Cost;
        }
    }
}