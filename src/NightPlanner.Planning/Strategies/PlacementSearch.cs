using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

internal sealed class PlacementSearch(RuleSet thisRules, PlanState thisPlan)
{
    private Dictionary<int, IReadOnlyList<SlotStarts>> KnownStarts { get; init; } = [];

    public PlacementSearch For(PlanState plan)
    {
        //For another plan of the same night with the same weather, visibility and instruments: what is already found stays valid.
        return new PlacementSearch(thisRules, plan)
        {
            KnownStarts = KnownStarts,
        };
    }
    public IReadOnlyList<SlotStarts> PossibleStarts(PlanningBlock block)
    {
        //Weather, visibility and the other conditions do not change while the plan is being filled.
        if(!KnownStarts.TryGetValue(block.Id, out IReadOnlyList<SlotStarts>? possible))
        {
            IEnumerable<SlotStarts> restricted = thisPlan.Conditions.Slots.Select(
                s => new SlotStarts(s, thisRules.RestrictByConditions(block, s, thisPlan))
            );
            possible = restricted.Where(s => !s.Starts.IsEmpty).ToList();
            KnownStarts.Add(block.Id, possible);
        }
        return possible;
    }
    public StartWindows RestrictAlone(PlanningBlock block, InstrumentSlot slot, StartWindows starts)
    {
        return thisRules.RestrictAlone(block, slot, thisPlan, starts);
    }
    public IReadOnlyList<Separation> SeparationsOf(PlanningBlock block, InstrumentSlot slot)
    {
        return thisRules.SeparationsOf(block, slot, thisPlan);
    }
    public bool Fits(PlannedAssignment assignment)
    {
        //The start has to come from PossibleStarts, so only the rules that depend on the plan are checked.
        StartWindows start = StartWindows.Of([new StartRange(assignment.Start, assignment.Start)]);
        return !thisRules.RestrictByPlan(assignment.Block, assignment.Slot, thisPlan, start).IsEmpty;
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