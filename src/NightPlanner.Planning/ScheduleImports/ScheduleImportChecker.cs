namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Checks an imported schedule on its own, without the archive.</summary>
public static class ScheduleImportChecker
{
    /// <summary>Largest number of records listed for a repeated block.</summary>
    public const int MaxRecordsPerDuplicate = 100;

    /// <summary>Finds the blocks that occur more than once.</summary>
    /// <param name="assignments">Assignments to search; they are sorted in place.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <returns>The first repeated blocks and the number of all of them.</returns>
    private static Excerpt<DuplicateBlock> FindDuplicates(ArraySegment<ImportedAssignment> assignments, int limit)
    {
        assignments.AsSpan().Sort(ImportOrder.ByBlock);
        int total = 0;
        List<DuplicateBlock> first = [];
        foreach(ArraySegment<ImportedAssignment> block in ImportGroups.Of(assignments, a => a.BlockId))
        {
            if(block.Count == 1)
            {
                continue;
            }
            total++;
            if(first.Count < limit)
            {
                //A block can be repeated in the whole file, and a report must not grow with the file.
                List<int> records = block.Take(MaxRecordsPerDuplicate).Select(a => a.Index).ToList();
                first.Add(new DuplicateBlock(block[0].BlockId, block.Count, records));
            }
        }
        return new Excerpt<DuplicateBlock>(total, first);
    }

    /// <summary>Builds the report for the collected records.</summary>
    /// <param name="collector">Checked records of the file.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <returns>The report on the records.</returns>
    internal static ImportReport Report(ImportCollector collector, int limit)
    {
        ArraySegment<ImportedAssignment> valid = collector.Valid;
        return new ImportReport(
            RecordCount: collector.RecordCount,
            ValidCount: valid.Count,
            TelescopeOverlaps: OverlapSearch.OnTelescopes(valid, limit),
            InstrumentOverlaps: OverlapSearch.OfInstruments(valid, limit),
            Duplicates: FindDuplicates(valid, limit),
            InvalidRecords: collector.InvalidRecords
        );
    }

    /// <summary>Checks the records and returns the report.</summary>
    /// <param name="records">Records to check.</param>
    /// <param name="known">Identifiers that records may refer to.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <returns>The report on the records.</returns>
    public static ImportReport Check(IReadOnlyList<ImportRecord> records, ImportReferences known, int limit)
    {
        ImportCollector collector = new(known, limit);
        foreach(ImportRecord record in records)
        {
            collector.Add(record);
        }
        return Report(collector, limit);
    }
}