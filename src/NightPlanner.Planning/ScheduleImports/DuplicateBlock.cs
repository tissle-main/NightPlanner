namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Block that occurs in a file more than once.</summary>
/// <param name="BlockId">Repeated block.</param>
/// <param name="RecordCount">Number of its records.</param>
/// <param name="Records">Positions of the first records in the file.</param>
public sealed record DuplicateBlock(int BlockId, int RecordCount, IReadOnlyList<int> Records);