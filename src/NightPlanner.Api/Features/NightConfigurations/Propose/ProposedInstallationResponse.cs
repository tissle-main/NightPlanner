namespace NightPlanner.Api.Features.NightConfigurations.Propose;

/// <summary>Proposed installation of an instrument.</summary>
/// <param name="TelescopeId">Telescope to install the instrument on.</param>
/// <param name="InstrumentId">Instrument to install.</param>
/// <param name="Value">Value of the blocks that the pair could observe.</param>
internal sealed record ProposedInstallationResponse(int TelescopeId, int InstrumentId, decimal Value);