namespace NightPlanner.Api.Features.NightConfigurations.Propose;

/// <summary>Proposed configuration of a night for all the sites.</summary>
/// <param name="Night">Date of the night.</param>
/// <param name="TotalValue">Total value of the proposed installations.</param>
/// <param name="ElapsedMs">Time of the calculation, in milliseconds.</param>
/// <param name="Sites">Proposal for each site.</param>
internal sealed record ConfigurationProposalResponse(DateOnly Night, decimal TotalValue, long ElapsedMs, IReadOnlyList<SiteProposalResponse> Sites);