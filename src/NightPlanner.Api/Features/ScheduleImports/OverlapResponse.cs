namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Two overlapping records in a response.</summary>
/// <param name="First">Record that comes first.</param>
/// <param name="Second">Record that comes second.</param>
internal sealed record OverlapResponse(ImportedAssignmentResponse First, ImportedAssignmentResponse Second);