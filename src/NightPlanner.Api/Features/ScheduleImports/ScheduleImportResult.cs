namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record ScheduleImportResult(
    string Policy,
    bool IsRejected,
    int SavedCount,
    int AlreadyArchivedCount,
    int DiscardedCount,
    ExcerptResponse<ArchiveConflictResponse> ArchiveConflicts,
    ImportReportResponse Report
);