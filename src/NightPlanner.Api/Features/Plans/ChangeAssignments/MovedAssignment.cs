namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal sealed record MovedAssignment(int? ObId, int? TelescopeId, int? InstrumentId, DateTimeOffset? Start);