using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

/// <summary>Telescope of a site with the properties that affect the time between observations.</summary>
/// <param name="siteId">Site where the telescope stands.</param>
/// <param name="name">Name of the telescope.</param>
/// <param name="changeOverMinutes">Time to switch to another instrument, in minutes.</param>
/// <param name="slewRateDegPerMin">Speed of turning to another target, in degrees per minute.</param>
/// <param name="settleMinutes">Time to settle after a slew, in minutes.</param>
/// <param name="ports">Number of instruments that can be installed at the same time.</param>
public sealed class Telescope(
    int siteId,
    string name,
    int changeOverMinutes,
    double slewRateDegPerMin,
    int settleMinutes,
    int ports
)
{
    #region Static
    /// <summary>Smallest number of instrument ports.</summary>
    public const int MinPorts = 1;

    /// <summary>Largest number of instrument ports.</summary>
    public const int MaxPorts = 3;
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Site where the telescope stands.</summary>
    public int SiteId { get; private set; } = siteId;

    /// <summary>Name of the telescope.</summary>
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.TelescopeNameInvalid, "Telescope name");

    /// <summary>Time to switch to another instrument, in minutes.</summary>
    public int ChangeOverMinutes { get; private set; } = Guard.AtLeast(
        value: changeOverMinutes,
        min: 0,
        code: ErrorCodes.TelescopeChangeOverInvalid,
        name: "Change-over minutes"
    );

    /// <summary>Speed of turning to another target, in degrees per minute.</summary>
    public double SlewRateDegPerMin { get; private set; } = Guard.Positive(slewRateDegPerMin, ErrorCodes.TelescopeSlewRateInvalid, "Slew rate");

    /// <summary>Time to settle after a slew, in minutes.</summary>
    public int SettleMinutes { get; private set; } = Guard.AtLeast(settleMinutes, 0, ErrorCodes.TelescopeSettleInvalid, "Settle minutes");

    /// <summary>Number of instruments that can be installed at the same time.</summary>
    public int Ports { get; private set; } = Guard.InRange(ports, MinPorts, MaxPorts, ErrorCodes.TelescopePortsInvalid, "Ports");
    #endregion
}