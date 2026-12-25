namespace NightPlanner.Planning.ScheduleImports;

internal static class ImportGroups
{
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