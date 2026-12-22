namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record InvalidRecordResponse(int Index, long? ObId, IReadOnlyList<string> Errors);