namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Counts all overlaps in a file and lists the first of them.</summary>
internal static class OverlapSearch
{
    /// <summary>Counts the overlapping pairs without listing them.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <returns>Number of the overlapping pairs.</returns>
    private static long Count(ArraySegment<ImportedAssignment> byStart)
    {
        //Every earlier assignment overlaps the current one unless it has already ended. Whatever has ended by the start of the
        //current one also started before it, so counting the ends is enough and no pair is looked at.
        long[] ends = new long[byStart.Count];
        for(int i = 0; i < byStart.Count; i++)
        {
            ends[i] = byStart[i].EndTicks;
        }
        Array.Sort(ends);
        long total = 0;
        int ended = 0;
        for(int i = 0; i < byStart.Count; i++)
        {
            while(HasEndedBy(byStart[i].Start.UtcTicks))
            {
                ended++;
            }
            total += i - ended;
        }
        return total;

        bool HasEndedBy(long moment)
        {
            return ended < ends.Length && ends[ended] <= moment;
        }
    }

    /// <summary>Counts the pairs that overlap on the same instrument and the same telescope.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <returns>Number of the overlapping pairs.</returns>
    private static long CountOnSameTelescope(ArraySegment<ImportedAssignment> assignments)
    {
        //One more sort instead of a copy per telescope: with a single instrument the copies would take as much memory as the import.
        assignments.AsSpan().Sort(ImportOrder.ByInstrumentAndTelescope);
        IEnumerable<ArraySegment<ImportedAssignment>> instruments = ImportGroups.Of(assignments, a => a.InstrumentId);
        return instruments.SelectMany(i => ImportGroups.Of(i, a => a.TelescopeId)).Sum(t => Count(t));
    }

    /// <summary>Returns the overlapping pairs one by one.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <returns>The overlapping pairs one by one.</returns>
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

    /// <summary>Returns the overlapping pairs that are on different telescopes.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <returns>The overlapping pairs that are on different telescopes.</returns>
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

    /// <summary>Finds overlaps on the same telescope.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <returns>The first overlaps and the number of all of them.</returns>
    public static Excerpt<Overlap> OnTelescopes(ArraySegment<ImportedAssignment> assignments, int limit)
    {
        //Sorts in place, here and below: a copy of a million records would take another 32 MB.
        assignments.AsSpan().Sort(ImportOrder.ByTelescope);
        List<ArraySegment<ImportedAssignment>> telescopes = ImportGroups.Of(assignments, a => a.TelescopeId).ToList();
        return new Excerpt<Overlap>(telescopes.Sum(t => Count(t)), telescopes.SelectMany(List).Take(limit).ToList());
    }

    /// <summary>Finds overlaps of the same instrument on different telescopes.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <returns>The first overlaps and the number of all of them.</returns>
    public static Excerpt<Overlap> OfInstruments(ArraySegment<ImportedAssignment> assignments, int limit)
    {
        long sameTelescope = CountOnSameTelescope(assignments);
        assignments.AsSpan().Sort(ImportOrder.ByInstrument);
        List<ArraySegment<ImportedAssignment>> instruments = ImportGroups.Of(assignments, a => a.InstrumentId).ToList();
        return new Excerpt<Overlap>(
            Total: instruments.Sum(i => Count(i)) - sameTelescope,
            Items: instruments.SelectMany(ListAcrossTelescopes).Take(limit).ToList()
        );
    }
}