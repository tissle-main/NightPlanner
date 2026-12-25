namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record ArchivedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);