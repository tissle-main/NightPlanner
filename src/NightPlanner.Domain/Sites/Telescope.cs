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
    public const int MaxPorts = 3;
    #endregion

    #region Instance
    public int Id { get; private set; }
    public int SiteId { get; private set; } = siteId;
    public string Name { get; private set; } = Guard.NotBlank(name, "telescope_name_required", "Telescope name");
    public int ChangeOverMinutes { get; private set; } = Guard.AtLeast(changeOverMinutes, 0, "telescope_change_over_invalid", "Change-over minutes");
    public double SlewRateDegPerMin { get; private set; } = Guard.Positive(slewRateDegPerMin, "telescope_slew_rate_invalid", "Slew rate");
    public int SettleMinutes { get; private set; } = Guard.AtLeast(settleMinutes, 0, "telescope_settle_invalid", "Settle minutes");
    public int Ports { get; private set; } = Guard.InRange(ports, 1, MaxPorts, "telescope_ports_invalid", "Ports");
    #endregion
}