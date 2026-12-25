namespace NightPlanner.Api.Features.NightConfigurations.Propose;

internal sealed record ConfigurationProposalResponse(DateOnly Night, decimal TotalValue, long ElapsedMs, IReadOnlyList<SiteProposalResponse> Sites);