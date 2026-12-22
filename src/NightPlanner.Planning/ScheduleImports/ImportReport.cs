namespace NightPlanner.Planning.ScheduleImports;

public sealed record ImportReport(
    int RecordCount,
    int ValidCount,
    Excerpt<Overlap> TelescopeOverlaps,
    Excerpt<Overlap> InstrumentOverlaps,
    Excerpt<DuplicateBlock> Duplicates,
    Excerpt<InvalidRecord> InvalidRecords
);