namespace NightPlanner.Planning.ScheduleImports;

public sealed record ImportedAssignment(
    int Index,
    int BlockId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End
);