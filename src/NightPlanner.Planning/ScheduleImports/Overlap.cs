namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Two assignments that overlap in time.</summary>
/// <param name="First">Assignment that comes first.</param>
/// <param name="Second">Assignment that comes second.</param>
public sealed record Overlap(ImportedAssignment First, ImportedAssignment Second);