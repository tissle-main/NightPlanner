namespace NightPlanner.Domain.Plans;

public sealed record PlanDiff(
    IReadOnlyList<PlanVersionAssignment> Added,
    IReadOnlyList<PlanVersionAssignment> Removed,
    IReadOnlyList<PlanMove> Moved,
    int Unchanged
)
{
    #region Static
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
    public bool IsEmpty
    {
        get => Added.Count == 0 && Removed.Count == 0 && Moved.Count == 0;
    }
    #endregion
}