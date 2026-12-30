namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

/// <summary>New dependencies of a block.</summary>
/// <param name="Dependencies">All the dependencies; the previous ones are replaced.</param>
internal sealed record ChangeDependenciesRequest(IReadOnlyList<RequestedDependency>? Dependencies);