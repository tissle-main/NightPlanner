namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record OverlapResponse(ImportedAssignmentResponse First, ImportedAssignmentResponse Second);