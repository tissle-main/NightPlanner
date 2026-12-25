namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record DuplicateResponse(int ObId, int RecordCount, IReadOnlyList<int> Records);