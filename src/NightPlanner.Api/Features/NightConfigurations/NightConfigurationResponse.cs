using NightPlanner.Domain.Nights;

namespace NightPlanner.Api.Features.NightConfigurations;

internal sealed record NightConfigurationResponse(int SiteId, DateOnly Night, IReadOnlyList<InstallationResponse> Installations)
{
    #region Static
    public static NightConfigurationResponse From(Night night)
    {
        IOrderedEnumerable<InstrumentInstallation> ordered = night.Installations.OrderBy(i => i.TelescopeId).ThenBy(i => i.InstrumentId);
        return new NightConfigurationResponse(
            SiteId: night.SiteId,
            Night: night.Date,
            Installations: ordered.Select(i => new InstallationResponse(i.TelescopeId, i.InstrumentId)).ToList()
        );
    }
    #endregion
}