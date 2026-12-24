namespace NightPlanner.Api.Features.Plans;

internal sealed record PlanAssignmentResponse(
    int AssignmentId,
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsToo
);