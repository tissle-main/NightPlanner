namespace NightPlanner.Api.Features.NightConfigurations.Propose;

internal sealed record ProposedInstallationResponse(int TelescopeId, int InstrumentId, decimal Value);