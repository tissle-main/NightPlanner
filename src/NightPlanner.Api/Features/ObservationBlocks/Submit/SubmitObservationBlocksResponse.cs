namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Submitted blocks.</summary>
/// <param name="Items">Identifiers given to the blocks.</param>
internal sealed record SubmitObservationBlocksResponse(IReadOnlyList<SubmittedObservationBlock> Items);