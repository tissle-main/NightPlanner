namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Assignment added during replanning.</summary>
/// <param name="ObId">Added observation block.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
internal sealed record AddedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);