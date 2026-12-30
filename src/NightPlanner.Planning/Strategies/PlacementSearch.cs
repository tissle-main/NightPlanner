using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Strategies;

/// <summary>Searches for possible places of blocks in a plan.</summary>
/// <param name="thisRules">Rules of planning.</param>
/// <param name="thisPlan">Plan in which places are looked for.</param>
internal sealed class PlacementSearch(RuleSet thisRules, PlanState thisPlan)
{
    /// <summary>Starts allowed by the conditions of the night, remembered by block.</summary>
    private Dictionary<int, IReadOnlyList<SlotStarts>> KnownStarts { get; init; } = [];

    /// <summary>Returns a search for another plan of the same night that shares the remembered starts.</summary>
    /// <param name="plan">Other plan of the same night.</param>
    /// <returns>A search for another plan of the same night that shares the remembered starts.</returns>
    public PlacementSearch For(PlanState plan)
    {
        //For another plan of the same night with the same weather, visibility and instruments: what is already found stays valid.
        return new PlacementSearch(thisRules, plan)
        {
            KnownStarts = KnownStarts,
        };
    }

    /// <summary>Returns the starts that the conditions of the night allow, by slot; slots without any are left out.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The starts that the conditions of the night allow, by slot; slots without any are left out.</returns>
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

    /// <summary>Returns those of the given starts that are allowed when the distance to other assignments is ignored.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="starts">Starts that are still possible.</param>
    /// <returns>Those of the given starts that are allowed when the distance to other assignments is ignored.</returns>
    public StartWindows RestrictAlone(PlanningBlock block, InstrumentSlot slot, StartWindows starts)
    {
        return thisRules.RestrictAlone(block, slot, thisPlan, starts);
    }

    /// <summary>Returns the starts that each of the other assignments makes impossible.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <returns>The starts that each of the other assignments makes impossible.</returns>
    public IReadOnlyList<Separation> SeparationsOf(PlanningBlock block, InstrumentSlot slot)
    {
        return thisRules.SeparationsOf(block, slot, thisPlan);
    }

    /// <summary>Tells whether the assignment can be added to the plan.</summary>
    /// <param name="assignment">Assignment to check.</param>
    /// <returns><c>true</c> if the assignment can be added to the plan; otherwise, <c>false</c>.</returns>
    public bool Fits(PlannedAssignment assignment)
    {
        //The start has to come from PossibleStarts, so only the rules that depend on the plan are checked.
        StartWindows start = StartWindows.Of([new StartRange(assignment.Start, assignment.Start)]);
        return !thisRules.RestrictByPlan(assignment.Block, assignment.Slot, thisPlan, start).IsEmpty;
    }

    /// <summary>Returns the earliest possible place of the block, or null when there is none.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The earliest possible place of the block, or null when there is none.</returns>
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