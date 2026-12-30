namespace NightPlanner.Api.Features.Plans;

/// <summary>Assignment of a plan in a response.</summary>
/// <param name="AssignmentId">Identifier of the assignment.</param>
/// <param name="ObId">Assigned observation block.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Planned start, UTC.</param>
/// <param name="End">Planned end, UTC, exclusive.</param>
/// <param name="IsToo">Whether the block is a target of opportunity.</param>
internal sealed record PlanAssignmentResponse(
    int AssignmentId,
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsToo
);