using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

internal sealed class PlacementSearch(RuleSet thisRules, PlanState thisPlan)
{
    private readonly Dictionary<int, IReadOnlyList<SlotStarts>> possibleStarts = [];

    private IReadOnlyList<SlotStarts> PossibleStarts(PlanningBlock block)
    {
        //Weather, visibility and the other conditions do not change while the plan is being filled.
        if(!this.possibleStarts.TryGetValue(block.Id, out IReadOnlyList<SlotStarts>? possible))
        {
            IEnumerable<SlotStarts> restricted = thisPlan.Conditions.Slots.Select(
                s => new SlotStarts(s, thisRules.RestrictByConditions(block, s, thisPlan))
            );
            possible = restricted.Where(s => !s.Starts.IsEmpty).ToList();
            this.possibleStarts.Add(block.Id, possible);
        }
        return possible;
    }
    public PlannedAssignment? FindEarliest(PlanningBlock block)
    {
        //Slots are ordered by identifiers and only an earlier start replaces the best one, so ties go to the smaller identifiers.
        PlannedAssignment? best = null;
        foreach(SlotStarts possible in PossibleStarts(block))
        {
            StartWindows starts = thisRules.RestrictByPlan(block, possible.Slot, thisPlan, possible.Starts);
            if(IsBetter(starts, best))
            {
                best = new PlannedAssignment(block, possible.Slot, starts.Earliest, starts.Earliest + block.DurationMinutes);
            }
        }
        return best;

        static bool IsBetter(StartWindows starts, PlannedAssignment? best)
        {
            return !starts.IsEmpty && (best is null || starts.Earliest < best.Start);
        }
    }
}