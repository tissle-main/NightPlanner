namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Dependency in a response.</summary>
/// <param name="PredecessorId">Block that has to be observed first.</param>
/// <param name="LagMinutes">Minimum time after the end of the predecessor, in minutes.</param>
internal sealed record DependencyResponse(int PredecessorId, int LagMinutes);