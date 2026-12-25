namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record InvalidRecordResponse(int Index, long? ObId, IReadOnlyList<string> Errors);