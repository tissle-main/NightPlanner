namespace NightPlanner.Planning.Snapshots;

/// <summary>Installed instrument as the planning sees it.</summary>
/// <param name="Id">Identifier of the instrument.</param>
/// <param name="Capabilities">What the instrument can do.</param>
public sealed record PlanningInstrument(int Id, IReadOnlyList<string> Capabilities);