namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningTelescope(int Id, int ChangeOverMinutes, IReadOnlyList<PlanningInstrument> InstalledInstruments);