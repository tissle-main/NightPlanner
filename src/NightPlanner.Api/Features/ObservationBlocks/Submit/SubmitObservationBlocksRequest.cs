namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal sealed record SubmitObservationBlocksRequest(IReadOnlyList<NewObservationBlock>? ObservationBlocks);