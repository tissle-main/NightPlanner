namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

internal sealed record ChangeDependenciesRequest(IReadOnlyList<RequestedDependency>? Dependencies);