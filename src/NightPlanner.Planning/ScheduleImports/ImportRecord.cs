namespace NightPlanner.Planning.ScheduleImports;

public sealed record ImportRecord(
    int Index,
    long? BlockId,
    long? TelescopeId,
    long? InstrumentId,
    DateTimeOffset? Start,
    DateTimeOffset? End
);