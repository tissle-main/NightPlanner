namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

internal sealed record RequestedDependency(int? ObservationBlockId, int LagMinutes);