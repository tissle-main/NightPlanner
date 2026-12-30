namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Assignment removed during replanning.</summary>
/// <param name="ObId">Removed observation block.</param>
/// <param name="TelescopeId">Telescope it was assigned to.</param>
/// <param name="InstrumentId">Instrument it was assigned to.</param>
/// <param name="Start">Previous start, UTC.</param>
/// <param name="End">Previous end, UTC, exclusive.</param>
/// <param name="Rule">Code of the rule that it broke.</param>
internal sealed record RemovedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End, string Rule);