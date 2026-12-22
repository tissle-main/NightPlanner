namespace NightPlanner.Planning.ScheduleImports;

public sealed record Excerpt<T>(long Total, IReadOnlyList<T> Items);