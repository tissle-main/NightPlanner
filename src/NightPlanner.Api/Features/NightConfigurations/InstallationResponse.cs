namespace NightPlanner.Api.Features.NightConfigurations;

/// <summary>Installed instrument in a response.</summary>
/// <param name="TelescopeId">Telescope that carries the instrument.</param>
/// <param name="InstrumentId">Installed instrument.</param>
internal sealed record InstallationResponse(int TelescopeId, int InstrumentId);