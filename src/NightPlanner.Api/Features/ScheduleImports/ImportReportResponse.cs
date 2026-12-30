namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Problems found within an imported file.</summary>
/// <param name="RecordCount">Number of all the records.</param>
/// <param name="ValidCount">Number of records without errors of their own.</param>
/// <param name="TelescopeOverlaps">Overlaps on the same telescope.</param>
/// <param name="InstrumentOverlaps">Overlaps of the same instrument on different telescopes.</param>
/// <param name="Duplicates">Blocks that occur more than once.</param>
/// <param name="InvalidRecords">Records with errors.</param>
/// <param name="ElapsedMs">Time of the check, in milliseconds.</param>
internal sealed record ImportReportResponse(
    int RecordCount,
    int ValidCount,
    ExcerptResponse<OverlapResponse> TelescopeOverlaps,
    ExcerptResponse<OverlapResponse> InstrumentOverlaps,
    ExcerptResponse<DuplicateResponse> Duplicates,
    ExcerptResponse<InvalidRecordResponse> InvalidRecords,
    long ElapsedMs
);