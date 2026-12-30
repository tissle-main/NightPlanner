namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Marks every imported assignment that conflicts with another one of the same file.</summary>
internal static class ConflictMarking
{
    /// <summary>Marks the overlapping assignments of one telescope.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    private static void MarkOverlaps(ArraySegment<ImportedAssignment> byStart, ImportMarks[] marks)
    {
        //An earlier assignment overlaps this one when the latest of their ends is after its start, a later one when the very next one
        //starts before its end. No pair is listed.
        DateTimeOffset latestEnd = DateTimeOffset.MinValue;
        for(int i = 0; i < byStart.Count; i++)
        {
            ImportedAssignment current = byStart[i];
            if(IsOverlapping(i))
            {
                marks[current.Index] |= ImportMarks.TelescopeOverlap;
            }
            latestEnd = current.End > latestEnd ? current.End : latestEnd;
        }

        bool IsOverlapping(int index)
        {
            ImportedAssignment current = byStart[index];
            bool overlapsNext = index + 1 < byStart.Count && byStart[index + 1].Start < current.End;
            return latestEnd > current.Start || overlapsNext;
        }
    }

    /// <summary>Marks the assignments of an instrument that overlap an earlier one on another telescope.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    private static void MarkOverlapsWithEarlier(ArraySegment<ImportedAssignment> byStart, ImportMarks[] marks)
    {
        //The latest end and the latest one on any other telescope are enough: at least one of them is not on the current telescope.
        int latestTelescope = 0;
        DateTimeOffset latestEnd = DateTimeOffset.MinValue;
        DateTimeOffset latestEndElsewhere = DateTimeOffset.MinValue;
        foreach(ImportedAssignment current in byStart)
        {
            bool isLatestTelescope = current.TelescopeId == latestTelescope;
            DateTimeOffset otherEnd = isLatestTelescope ? latestEndElsewhere : latestEnd;
            if(otherEnd > current.Start)
            {
                marks[current.Index] |= ImportMarks.InstrumentOverlap;
            }
            if(current.End > latestEnd)
            {
                latestEndElsewhere = isLatestTelescope ? latestEndElsewhere : latestEnd;
                latestTelescope = current.TelescopeId;
                latestEnd = current.End;
            }
            else if(IsLaterElsewhere(current, isLatestTelescope))
            {
                latestEndElsewhere = current.End;
            }
        }

        bool IsLaterElsewhere(ImportedAssignment current, bool isLatestTelescope)
        {
            return !isLatestTelescope && current.End > latestEndElsewhere;
        }
    }

    /// <summary>Marks the assignments of an instrument that overlap a later one on another telescope.</summary>
    /// <param name="byStart">Assignments ordered by start, all of one telescope or instrument.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    private static void MarkOverlapsWithLater(ArraySegment<ImportedAssignment> byStart, ImportMarks[] marks)
    {
        //The nearest later assignment on another telescope is also the one that starts first.
        int next = byStart.Count;
        for(int i = byStart.Count - 2; i >= 0; i--)
        {
            ImportedAssignment current = byStart[i];
            if(byStart[i + 1].TelescopeId != current.TelescopeId)
            {
                next = i + 1;
            }
            if(IsOverlappingNext(current))
            {
                marks[current.Index] |= ImportMarks.InstrumentOverlap;
            }
        }

        bool IsOverlappingNext(ImportedAssignment current)
        {
            return next < byStart.Count && byStart[next].Start < current.End;
        }
    }

    /// <summary>Marks overlaps on the same telescope.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    public static void MarkTelescopes(ArraySegment<ImportedAssignment> assignments, ImportMarks[] marks)
    {
        assignments.AsSpan().Sort(ImportOrder.ByTelescope);
        foreach(ArraySegment<ImportedAssignment> telescope in ImportGroups.Of(assignments, a => a.TelescopeId))
        {
            MarkOverlaps(telescope, marks);
        }
    }

    /// <summary>Marks overlaps of the same instrument on different telescopes.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    public static void MarkInstruments(ArraySegment<ImportedAssignment> assignments, ImportMarks[] marks)
    {
        assignments.AsSpan().Sort(ImportOrder.ByInstrument);
        foreach(ArraySegment<ImportedAssignment> instrument in ImportGroups.Of(assignments, a => a.InstrumentId))
        {
            MarkOverlapsWithEarlier(instrument, marks);
            MarkOverlapsWithLater(instrument, marks);
        }
    }

    /// <summary>Marks all the records of a block that occurs more than once.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="marks">Marks by the position of the record in the file; new ones are added here.</param>
    public static void MarkDuplicates(ArraySegment<ImportedAssignment> assignments, ImportMarks[] marks)
    {
        assignments.AsSpan().Sort(ImportOrder.ByBlock);
        foreach(ArraySegment<ImportedAssignment> block in RepeatedBlocks())
        {
            foreach(ImportedAssignment repeated in block)
            {
                marks[repeated.Index] |= ImportMarks.Duplicate;
            }
        }

        IEnumerable<ArraySegment<ImportedAssignment>> RepeatedBlocks()
        {
            return ImportGroups.Of(assignments, a => a.BlockId).Where(b => b.Count > 1);
        }
    }
}