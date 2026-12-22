namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record DuplicateResponse(int ObId, IReadOnlyList<int> Records);