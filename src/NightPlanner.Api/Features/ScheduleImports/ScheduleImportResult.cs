namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Result of an import job.</summary>
/// <param name="Policy">Policy for conflicts that was applied.</param>
/// <param name="IsRejected">Whether the whole import was rejected.</param>
/// <param name="SavedCount">Number of saved records.</param>
/// <param name="AlreadyArchivedCount">Number of records that were already in the archive.</param>
/// <param name="DiscardedCount">Number of valid records that were not saved.</param>
/// <param name="ArchiveConflicts">Conflicts with the archive.</param>
/// <param name="Report">Problems found within the file.</param>
internal sealed record ScheduleImportResult(
    string Policy,
    bool IsRejected,
    int SavedCount,
    int AlreadyArchivedCount,
    int DiscardedCount,
    ExcerptResponse<ArchiveConflictResponse> ArchiveConflicts,
    ImportReportResponse Report
);