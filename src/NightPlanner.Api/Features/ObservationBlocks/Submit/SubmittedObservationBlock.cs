namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Submitted block.</summary>
/// <param name="ClientKey">Client key from the request.</param>
/// <param name="Id">Identifier given to the block.</param>
internal sealed record SubmittedObservationBlock(string? ClientKey, int Id);