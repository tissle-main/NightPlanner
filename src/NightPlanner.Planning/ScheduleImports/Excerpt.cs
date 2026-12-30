namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Beginning of a long list together with its full size.</summary>
/// <typeparam name="T">Type of the items.</typeparam>
/// <param name="Total">Number of all the items.</param>
/// <param name="Items">First items of the list.</param>
public sealed record Excerpt<T>(long Total, IReadOnlyList<T> Items);