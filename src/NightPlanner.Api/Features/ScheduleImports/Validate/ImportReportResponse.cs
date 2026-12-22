namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record ImportReportResponse(
    int RecordCount,
    int ValidCount,
    ExcerptResponse<OverlapResponse> TelescopeOverlaps,
    ExcerptResponse<OverlapResponse> InstrumentOverlaps,
    ExcerptResponse<DuplicateResponse> Duplicates,
    ExcerptResponse<InvalidRecordResponse> InvalidRecords,
    long ElapsedMs
);