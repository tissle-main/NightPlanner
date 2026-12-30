namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Splits sorted assignments into groups.</summary>
internal static class ImportGroups
{
    /// <summary>Returns the runs of assignments with the same key without copying them.</summary>
    /// <param name="sorted">Assignments ordered by the key.</param>
    /// <param name="keyOf">Returns the key of an assignment.</param>
    /// <returns>The runs of assignments with the same key.</returns>
    public static IEnumerable<ArraySegment<ImportedAssignment>> Of(ArraySegment<ImportedAssignment> sorted, Func<ImportedAssignment, int> keyOf)
    {
        int start = 0;
        for(int i = 1; i <= sorted.Count; i++)
        {
            if(IsGroupEnd(i))
            {
                yield return sorted.Slice(start, i - start);
                start = i;
            }
        }

        bool IsGroupEnd(int index)
        {
            return index == sorted.Count || keyOf(sorted[index]) != keyOf(sorted[start]);
        }
    }
}