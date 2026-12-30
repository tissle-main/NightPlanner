namespace NightPlanner.Planning.Snapshots;

/// <summary>Telescope as the planning sees it.</summary>
/// <param name="Id">Identifier of the telescope.</param>
/// <param name="ChangeOverMinutes">Time to switch to another instrument, in minutes.</param>
/// <param name="SlewRateDegPerMin">Speed of turning to another target, in degrees per minute.</param>
/// <param name="SettleMinutes">Time to settle after a slew, in minutes.</param>
/// <param name="InstalledInstruments">Instruments installed for the night.</param>
public sealed record PlanningTelescope(
    int Id,
    int ChangeOverMinutes,
    double SlewRateDegPerMin,
    int SettleMinutes,
    IReadOnlyList<PlanningInstrument> InstalledInstruments
);