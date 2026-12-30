namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Batch of blocks to submit.</summary>
/// <param name="ObservationBlocks">Blocks of the batch.</param>
internal sealed record SubmitObservationBlocksRequest(IReadOnlyList<NewObservationBlock>? ObservationBlocks);