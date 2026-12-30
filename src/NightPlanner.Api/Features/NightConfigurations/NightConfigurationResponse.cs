using NightPlanner.Domain.Nights;

namespace NightPlanner.Api.Features.NightConfigurations;

/// <summary>Installed instruments of a night.</summary>
/// <param name="SiteId">Site of the night.</param>
/// <param name="Night">Date of the night.</param>
/// <param name="Installations">Installed instruments, ordered by telescope.</param>
internal sealed record NightConfigurationResponse(int SiteId, DateOnly Night, IReadOnlyList<InstallationResponse> Installations)
{
    #region Static
    /// <summary>Converts a night to a response.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <returns>The converted response.</returns>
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