using NightPlanner.Domain.Archive;

namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Imported assignment that contradicts the archive.</summary>
/// <param name="Imported">Assignment from the file.</param>
/// <param name="Archived">Assignment from the archive that it conflicts with.</param>
public sealed record ArchiveConflict(ImportedAssignment Imported, ArchivedAssignment Archived);