using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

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
    public const int MinPorts = 1;
    public const int MaxPorts = 3;
    #endregion

    #region Instance
    public int Id { get; internal init; }
    public int SiteId { get; private set; } = siteId;
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.TelescopeNameInvalid, "Telescope name");
    public int ChangeOverMinutes { get; private set; } = Guard.AtLeast(
        value: changeOverMinutes,
        min: 0,
        code: ErrorCodes.TelescopeChangeOverInvalid,
        name: "Change-over minutes"
    );
    public double SlewRateDegPerMin { get; private set; } = Guard.Positive(slewRateDegPerMin, ErrorCodes.TelescopeSlewRateInvalid, "Slew rate");
    public int SettleMinutes { get; private set; } = Guard.AtLeast(settleMinutes, 0, ErrorCodes.TelescopeSettleInvalid, "Settle minutes");
    public int Ports { get; private set; } = Guard.InRange(ports, MinPorts, MaxPorts, ErrorCodes.TelescopePortsInvalid, "Ports");
    #endregion
}