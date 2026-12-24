namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningTelescope(
    int Id,
    int ChangeOverMinutes,
    double SlewRateDegPerMin,
    int SettleMinutes,
    IReadOnlyList<PlanningInstrument> InstalledInstruments
);