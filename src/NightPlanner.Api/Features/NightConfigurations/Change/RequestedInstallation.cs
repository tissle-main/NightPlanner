namespace NightPlanner.Api.Features.NightConfigurations.Change;

/// <summary>Instrument to install.</summary>
/// <param name="TelescopeId">Telescope to install it on.</param>
/// <param name="InstrumentId">Instrument to install.</param>
internal sealed record RequestedInstallation(int? TelescopeId, int? InstrumentId);