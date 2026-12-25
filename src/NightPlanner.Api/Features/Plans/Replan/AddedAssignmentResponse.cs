namespace NightPlanner.Api.Features.Plans.Replan;

internal sealed record AddedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);