namespace NightPlanner.Planning.Snapshots;

/// <summary>Target as the planning sees it.</summary>
/// <param name="Id">Identifier of the target.</param>
/// <param name="RightAscensionDeg">Right ascension, in degrees.</param>
/// <param name="DeclinationDeg">Declination, in degrees.</param>
public sealed record PlanningTarget(int Id, double RightAscensionDeg, double DeclinationDeg);