using NightPlanner.Domain.Archive;

namespace NightPlanner.Planning.ScheduleImports;

public sealed record ArchiveConflict(ImportedAssignment Imported, ArchivedAssignment Archived);