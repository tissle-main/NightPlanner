namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record OverlapResponse(ImportedAssignmentResponse First, ImportedAssignmentResponse Second);