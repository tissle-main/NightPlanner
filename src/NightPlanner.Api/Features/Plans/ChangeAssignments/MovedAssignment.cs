namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

/// <summary>Block to move within a plan; values that are not given do not change.</summary>
/// <param name="ObId">Observation block to move.</param>
/// <param name="TelescopeId">New telescope.</param>
/// <param name="InstrumentId">New instrument.</param>
/// <param name="Start">New start, UTC.</param>
internal sealed record MovedAssignment(int? ObId, int? TelescopeId, int? InstrumentId, DateTimeOffset? Start);