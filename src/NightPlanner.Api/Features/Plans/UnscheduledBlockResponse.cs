namespace NightPlanner.Api.Features.Plans;

/// <summary>Block that did not get into a plan.</summary>
/// <param name="ObId">Identifier of the block.</param>
/// <param name="Reason">Code of the reason.</param>
internal sealed record UnscheduledBlockResponse(int ObId, string Reason);