using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Searches for the place where a target of opportunity displaces the least value.</summary>
/// <param name="thisRules">Rules of planning.</param>
/// <param name="thisPlan">Plan in which places are looked for.</param>
/// <param name="thisMovable">Assignments that can be displaced, by block.</param>
internal sealed class DisplacementSearch(RuleSet thisRules, PlanState thisPlan, IReadOnlyDictionary<int, PlannedAssignment> thisMovable)
{
    #region Static
    /// <summary>Returns the starts among which the cheapest one is found.</summary>
    /// <param name="possible">Starts that the conditions of the night allow.</param>
    /// <param name="separations">Starts that other assignments make impossible.</param>
    /// <returns>The starts among which the cheapest one is found.</returns>
    private static List<int> CandidateStarts(StartWindows possible, IEnumerable<Separation> separations)
    {
        //The cost falls only right after the end of a forbidden range, so the earliest of the cheapest starts is one of these.
        IEnumerable<int> firsts = possible.Ranges.Select(r => r.First);
        List<int> starts = firsts.Concat(separations.Select(s => s.Forbidden.Last + 1)).Distinct().Order().ToList();
        List<int> candidates = [];
        int range = 0;
        foreach(int start in starts)
        {
            while(IsPast(start))
            {
                range++;
            }
            if(IsInRange(start))
            {
                candidates.Add(start);
            }
        }
        return candidates;

        bool IsPast(int start)
        {
            return range < possible.Ranges.Count && possible.Ranges[range].Last < start;
        }

        bool IsInRange(int start)
        {
            return range < possible.Ranges.Count && possible.Ranges[range].Contains(start);
        }
    }
    #endregion

    #region Instance
    /// <summary>Finds what has to be displaced together.</summary>
    private readonly DependentAssignments dependents = new(thisMovable);

    /// <summary>Tells whether the assignment that is in the way can be displaced.</summary>
    /// <param name="separation">Assignment that limits the block.</param>
    /// <returns><c>true</c> if the assignment that is in the way can be displaced; otherwise, <c>false</c>.</returns>
    private bool IsMovable(Separation separation)
    {
        return thisMovable.ContainsKey(separation.Other.Block.Id);
    }

    /// <summary>Returns the cheapest place on the slot, the earliest of equal ones, or null when there is none.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="possible">Starts that the conditions of the night allow.</param>
    /// <returns>The cheapest place on the slot, the earliest of equal ones, or null when there is none.</returns>
    public Displacement? FindCheapest(PlanningBlock block, InstrumentSlot slot, StartWindows possible)
    {
        ILookup<bool, Separation> separations = thisRules.SeparationsOf(block, slot, thisPlan).ToLookup(IsMovable);
        StartWindows starts = possible.Except(StartWindows.Of(separations[false].Select(s => s.Forbidden)));
        List<Separation> entering = separations[true].OrderBy(s => s.Forbidden.First).ToList();
        List<Separation> leaving = separations[true].OrderBy(s => s.Forbidden.Last).ToList();

        DisplacedSet displaced = new(thisPlan.Conditions, this.dependents);
        Displacement? best = null;
        int entered = 0;
        int left = 0;
        foreach(int start in CandidateStarts(starts, entering))
        {
            for(; HasEntered(start); entered++)
            {
                displaced.Add(entering[entered].Other);
            }
            for(; HasLeft(start); left++)
            {
                displaced.Remove(leaving[left].Other);
            }
            if(IsCheaper(displaced.Cost))
            {
                best = new Displacement(slot, start, displaced.Cost);
            }
        }
        return best;

        bool HasEntered(int start)
        {
            return entered < entering.Count && entering[entered].Forbidden.First <= start;
        }

        bool HasLeft(int start)
        {
            return left < leaving.Count && leaving[left].Forbidden.Last < start;
        }

        bool IsCheaper(long cost)
        {
            return best is null || cost < best.Cost;
        }
    }

    /// <summary>Returns the assignments that are in the way of the new one.</summary>
    /// <param name="assignment">New assignment.</param>
    /// <returns>The assignments that are in the way of the new one.</returns>
    public IReadOnlyList<PlannedAssignment> OverlappedBy(PlannedAssignment assignment)
    {
        IEnumerable<Separation> separations = thisRules.SeparationsOf(assignment.Block, assignment.Slot, thisPlan);
        return separations.Where(s => s.Forbidden.Contains(assignment.Start)).Select(s => s.Other).DistinctBy(o => o.Block.Id).ToList();
    }

    /// <summary>Returns the assignments with everything that depends on them, ordered by start.</summary>
    /// <param name="overlapped">Assignments that are in the way.</param>
    /// <returns>The assignments with everything that depends on them, ordered by start.</returns>
    public IReadOnlyList<PlannedAssignment> WithDependents(IEnumerable<PlannedAssignment> overlapped)
    {
        IEnumerable<PlannedAssignment> all = overlapped.SelectMany(this.dependents.With).DistinctBy(a => a.Block.Id);
        return all.OrderBy(a => a.Start).ThenBy(a => a.Block.Id).ToList();
    }
    #endregion
}