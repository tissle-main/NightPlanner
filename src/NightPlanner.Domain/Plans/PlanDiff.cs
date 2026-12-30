namespace NightPlanner.Domain.Plans;

/// <summary>Difference between two sets of assignments.</summary>
/// <param name="Added">Assignments that are only in the second set.</param>
/// <param name="Removed">Assignments that are only in the first set.</param>
/// <param name="Moved">Blocks with another telescope, instrument or time.</param>
/// <param name="Unchanged">Number of blocks with the same place and time.</param>
public sealed record PlanDiff(
    IReadOnlyList<PlanVersionAssignment> Added,
    IReadOnlyList<PlanVersionAssignment> Removed,
    IReadOnlyList<PlanMove> Moved,
    int Unchanged
)
{
    #region Static
    /// <summary>Compares two sets of assignments block by block.</summary>
    /// <param name="from">Assignments before the change.</param>
    /// <param name="to">Assignments after the change.</param>
    /// <returns>The added, removed and moved assignments.</returns>
    public static PlanDiff Between(IReadOnlyList<PlanVersionAssignment> from, IReadOnlyList<PlanVersionAssignment> to)
    {
        Dictionary<int, PlanVersionAssignment> left = from.ToDictionary(a => a.ObservationBlockId);
        List<PlanVersionAssignment> added = [];
        List<PlanMove> moved = [];
        int unchanged = 0;
        foreach(PlanVersionAssignment assignment in to)
        {
            if(!left.Remove(assignment.ObservationBlockId, out PlanVersionAssignment? previous))
            {
                added.Add(assignment);
            }
            else if(previous == assignment)
            {
                unchanged++;
            }
            else
            {
                moved.Add(new PlanMove(previous, assignment));
            }
        }

        //In the order of the input, so that the result does not depend on the dictionary.
        List<PlanVersionAssignment> removed = from.Where(a => left.ContainsKey(a.ObservationBlockId)).ToList();
        return new PlanDiff(added, removed, moved, unchanged);
    }
    #endregion

    #region Instance
    /// <summary>Whether the sets are the same.</summary>
    public bool IsEmpty
    {
        get => Added.Count == 0 && Removed.Count == 0 && Moved.Count == 0;
    }
    #endregion
}