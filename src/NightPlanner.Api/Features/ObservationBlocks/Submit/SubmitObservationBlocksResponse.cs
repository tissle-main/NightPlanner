namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal sealed record SubmitObservationBlocksResponse(IReadOnlyList<SubmittedObservationBlock> Items);