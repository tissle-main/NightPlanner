namespace NightPlanner.Planning.ScheduleImports;

public static class ScheduleImportChecker
{
    public const int MaxRecordsPerDuplicate = 100;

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