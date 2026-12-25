namespace NightPlanner.Planning.ScheduleImports;

public sealed record DuplicateBlock(int BlockId, int RecordCount, IReadOnlyList<int> Records);