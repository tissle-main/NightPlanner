namespace NightPlanner.Planning.ScheduleImports;

public sealed record ArchiveImportResult(
    ImportReport Report,
    Excerpt<ArchiveConflict> ArchiveConflicts,
    int AlreadyArchivedCount,
    bool IsRejected,
    ArraySegment<ImportedAssignment> Kept
);