namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal sealed record AddedAssignment(int? ObId, int? TelescopeId, int? InstrumentId, DateTimeOffset? Start);