namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Dependency of a new block; names either another block of the batch or an existing one.</summary>
/// <param name="ClientKey">Client key of a predecessor from the same batch.</param>
/// <param name="ObservationBlockId">Identifier of an existing predecessor.</param>
/// <param name="LagMinutes">Minimum time after the end of the predecessor, in minutes.</param>
internal sealed record NewDependency(string? ClientKey, int? ObservationBlockId, int LagMinutes);