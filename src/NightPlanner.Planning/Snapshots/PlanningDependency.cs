namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningDependency(int PredecessorId, int LagMinutes, DateTimeOffset? PredecessorCompletedAt);