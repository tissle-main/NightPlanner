namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

/// <summary>Dependency on an existing block.</summary>
/// <param name="ObservationBlockId">Block that has to be observed first.</param>
/// <param name="LagMinutes">Minimum time after the end of the predecessor, in minutes.</param>
internal sealed record RequestedDependency(int? ObservationBlockId, int LagMinutes);