namespace NightPlanner.Api.Features.NightConfigurations.Propose;

/// <summary>Proposed configuration of a site.</summary>
/// <param name="SiteId">Site of the proposal.</param>
/// <param name="Installations">Proposed installations.</param>
internal sealed record SiteProposalResponse(int SiteId, IReadOnlyList<ProposedInstallationResponse> Installations);