namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Problems found within an imported file.</summary>
/// <param name="RecordCount">Number of all the records.</param>
/// <param name="ValidCount">Number of records without errors of their own.</param>
/// <param name="TelescopeOverlaps">Overlaps on the same telescope.</param>
/// <param name="InstrumentOverlaps">Overlaps of the same instrument on different telescopes.</param>
/// <param name="Duplicates">Blocks that occur more than once.</param>
/// <param name="InvalidRecords">Records with errors.</param>
public sealed record ImportReport(
    int RecordCount,
    int ValidCount,
    Excerpt<Overlap> TelescopeOverlaps,
    Excerpt<Overlap> InstrumentOverlaps,
    Excerpt<DuplicateBlock> Duplicates,
    Excerpt<InvalidRecord> InvalidRecords
);