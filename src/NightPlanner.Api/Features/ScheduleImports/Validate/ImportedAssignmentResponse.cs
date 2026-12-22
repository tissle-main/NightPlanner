namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record ImportedAssignmentResponse(
    int Index,
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End
);