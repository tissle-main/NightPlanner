namespace NightPlanner.Api.Features.NightConfigurations.Propose;

internal sealed record SiteProposalResponse(int SiteId, IReadOnlyList<ProposedInstallationResponse> Installations);