namespace NightPlanner.Planning.ScheduleImports;

public sealed record DuplicateBlock(int BlockId, IReadOnlyList<int> Records);