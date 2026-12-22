namespace NightPlanner.Planning.ScheduleImports;

internal static class OverlapSearch
{
    private static IEnumerable<ArraySegment<ImportedAssignment>> GroupsOf(ImportedAssignment[] sorted, Func<ImportedAssignment, int> keyOf)
    {
        int start = 0;
        for(int i = 1; i <= sorted.Length; i++)
        {
            if(IsGroupEnd(i))
            {
                yield return new ArraySegment<ImportedAssignment>(sorted, start, i - start);
                start = i;
            }
        }

        bool IsGroupEnd(int index)
        {
            return index == sorted.Length || keyOf(sorted[index]) != keyOf(sorted[start]);
        }
    }
    private static long Count(IReadOnlyList<ImportedAssignment> byStart)
    {
        //Every earlier assignment overlaps the current one unless it has already ended. Whatever has ended by the start of the
        //current one also started before it, so counting the ends is enough and no pair is looked at.
        DateTimeOffset[] ends = byStart.Select(a => a.End).ToArray();
        Array.Sort(ends);
        long total = 0;
        int ended = 0;
        for(int i = 0; i < byStart.Count; i++)
        {
            while(HasEndedBy(byStart[i].Start))
            {
                ended++;
            }
            total += i - ended;
        }
        return total;

        bool HasEndedBy(DateTimeOffset moment)
        {
            return ended < ends.Length && ends[ended] <= moment;
        }
    }
    private static long CountAcrossTelescopes(IReadOnlyList<ImportedAssignment> byStart)
    {
        //Grouping keeps the order by start inside each group.
        long sameTelescope = byStart.GroupBy(a => a.TelescopeId).Sum(g => Count(g.ToList()));
        return Count(byStart) - sameTelescope;
    }
    private static IEnumerable<Overlap> List(ArraySegment<ImportedAssignment> byStart)
    {
        for(int i = 0; i < byStart.Count; i++)
        {
            for(int j = i + 1; StartsBeforeEnd(j, i); j++)
            {
                yield return new Overlap(byStart[i], byStart[j]);
            }
        }

        bool StartsBeforeEnd(int later, int earlier)
        {
            return later < byStart.Count && byStart[later].Start < byStart[earlier].End;
        }
    }
    private static IEnumerable<Overlap> ListAcrossTelescopes(ArraySegment<ImportedAssignment> byStart)
    {
        //Assignments of the same telescope are jumped over in one step. Walking through them would make the search quadratic
        //when an instrument has many overlaps on one telescope and none between telescopes.
        int[] nextTelescope = new int[byStart.Count];
        for(int i = byStart.Count - 1; i >= 0; i--)
        {
            bool isLastOfRun = i + 1 == byStart.Count || byStart[i + 1].TelescopeId != byStart[i].TelescopeId;
            nextTelescope[i] = isLastOfRun ? i + 1 : nextTelescope[i + 1];
        }
        for(int i = 0; i < byStart.Count; i++)
        {
            int j = nextTelescope[i];
            while(StartsBeforeEnd(j, i))
            {
                if(byStart[j].TelescopeId == byStart[i].TelescopeId)
                {
                    j = nextTelescope[j];
                    continue;
                }
                yield return new Overlap(byStart[i], byStart[j]);
                j++;
            }
        }

        bool StartsBeforeEnd(int later, int earlier)
        {
            return later < byStart.Count && byStart[later].Start < byStart[earlier].End;
        }
    }
    public static Excerpt<Overlap> OnTelescopes(IReadOnlyList<ImportedAssignment> assignments, int limit)
    {
        ImportedAssignment[] sorted = assignments.ToArray();
        Array.Sort(sorted, ImportOrder.ByTelescope);
        List<ArraySegment<ImportedAssignment>> telescopes = GroupsOf(sorted, a => a.TelescopeId).ToList();
        return new Excerpt<Overlap>(telescopes.Sum(t => Count(t)), telescopes.SelectMany(List).Take(limit).ToList());
    }
    public static Excerpt<Overlap> OfInstruments(IReadOnlyList<ImportedAssignment> assignments, int limit)
    {
        ImportedAssignment[] sorted = assignments.ToArray();
        Array.Sort(sorted, ImportOrder.ByInstrument);
        List<ArraySegment<ImportedAssignment>> instruments = GroupsOf(sorted, a => a.InstrumentId).ToList();
        return new Excerpt<Overlap>(
            Total: instruments.Sum(i => CountAcrossTelescopes(i)),
            Items: instruments.SelectMany(ListAcrossTelescopes).Take(limit).ToList()
        );
    }
}