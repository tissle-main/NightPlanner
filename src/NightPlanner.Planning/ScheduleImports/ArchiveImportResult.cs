namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Decision about an import.</summary>
/// <param name="Report">Problems found within the file.</param>
/// <param name="ArchiveConflicts">Conflicts with the archive.</param>
/// <param name="AlreadyArchivedCount">Number of records that are already in the archive.</param>
/// <param name="IsRejected">Whether the whole import is rejected.</param>
/// <param name="Kept">Assignments to save.</param>
public sealed record ArchiveImportResult(
    ImportReport Report,
    Excerpt<ArchiveConflict> ArchiveConflicts,
    int AlreadyArchivedCount,
    bool IsRejected,
    ArraySegment<ImportedAssignment> Kept
);