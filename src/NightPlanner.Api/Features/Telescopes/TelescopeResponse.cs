namespace NightPlanner.Api.Features.Telescopes;

internal sealed record TelescopeResponse(
    int Id,
    int SiteId,
    string Name,
    int ChangeOverMinutes,
    double SlewRateDegPerMin,
    int SettleMinutes,
    int Ports
);