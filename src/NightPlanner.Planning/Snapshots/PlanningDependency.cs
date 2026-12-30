namespace NightPlanner.Planning.Snapshots;

/// <summary>Dependency as the planning sees it.</summary>
/// <param name="PredecessorId">Block that has to be observed first.</param>
/// <param name="LagMinutes">Minimum time after the end of the predecessor, in minutes.</param>
/// <param name="PredecessorCompletedAt">End of the completed predecessor; null when it is not completed.</param>
public sealed record PlanningDependency(int PredecessorId, int LagMinutes, DateTimeOffset? PredecessorCompletedAt);