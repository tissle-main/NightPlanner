namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Conflict of an imported record with the archive.</summary>
/// <param name="Record">Imported record.</param>
/// <param name="Archived">Archived observation that it conflicts with.</param>
internal sealed record ArchiveConflictResponse(ImportedAssignmentResponse Record, ArchivedAssignmentResponse Archived);