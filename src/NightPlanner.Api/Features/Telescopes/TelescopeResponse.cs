namespace NightPlanner.Api.Features.Telescopes;

/// <summary>Telescope in a response.</summary>
/// <param name="Id">Identifier of the telescope.</param>
/// <param name="SiteId">Site of the telescope.</param>
/// <param name="Name">Name of the telescope.</param>
/// <param name="ChangeOverMinutes">Time to switch to another instrument, in minutes.</param>
/// <param name="SlewRateDegPerMin">Speed of turning to another target, in degrees per minute.</param>
/// <param name="SettleMinutes">Time to settle after a slew, in minutes.</param>
/// <param name="Ports">Number of instruments that can be installed at the same time.</param>
internal sealed record TelescopeResponse(
    int Id,
    int SiteId,
    string Name,
    int ChangeOverMinutes,
    double SlewRateDegPerMin,
    int SettleMinutes,
    int Ports
);