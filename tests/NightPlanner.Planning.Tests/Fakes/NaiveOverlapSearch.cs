using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class NaiveOverlapSearch
{
    private static Excerpt<Overlap> Compare(
        IReadOnlyList<ImportedAssignment> assignments,
        int limit,
        Comparison<ImportedAssignment> order,
        Func<ImportedAssignment, ImportedAssignment, bool> isSameResource
    )
    {
        ImportedAssignment[] sorted = assignments.ToArray();
        Array.Sort(sorted, order);
        long total = 0;
        List<Overlap> items = [];
        for(int i = 0; i < sorted.Length; i++)
        {
            for(int j = i + 1; j < sorted.Length; j++)
            {
                ImportedAssignment first = sorted[i];
                ImportedAssignment second = sorted[j];
                if(!IsOverlap(first, second))
                {
                    continue;
                }
                total++;
                if(items.Count < limit)
                {
                    items.Add(new Overlap(first, second));
                }
            }
        }
        return new Excerpt<Overlap>(total, items);

        bool IsOverlap(ImportedAssignment first, ImportedAssignment second)
        {
            return isSameResource(first, second) && first.Start < second.End && second.Start < first.End;
        }
    }
    public static Excerpt<Overlap> OnTelescopes(IReadOnlyList<ImportedAssignment> assignments, int limit)
    {
        return Compare(
            assignments: assignments,
            limit: limit,
            order: ImportOrder.ByTelescope,
            isSameResource: static bool(ImportedAssignment a, ImportedAssignment b) =>
            {
                return a.TelescopeId == b.TelescopeId;
            }
        );
    }
    public static Excerpt<Overlap> OfInstruments(IReadOnlyList<ImportedAssignment> assignments, int limit)
    {
        return Compare(
            assignments: assignments,
            limit: limit,
            order: ImportOrder.ByInstrument,
            isSameResource: static bool(ImportedAssignment a, ImportedAssignment b) =>
            {
                return a.InstrumentId == b.InstrumentId && a.TelescopeId != b.TelescopeId;
            }
        );
    }
}