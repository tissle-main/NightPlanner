namespace NightPlanner.Planning.ScheduleImports;

public sealed record InvalidRecord(int Index, long? BlockId, IReadOnlyList<string> Errors);