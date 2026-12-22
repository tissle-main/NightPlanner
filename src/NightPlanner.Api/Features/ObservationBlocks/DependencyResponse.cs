namespace NightPlanner.Api.Features.ObservationBlocks;

internal sealed record DependencyResponse(int PredecessorId, int LagMinutes);