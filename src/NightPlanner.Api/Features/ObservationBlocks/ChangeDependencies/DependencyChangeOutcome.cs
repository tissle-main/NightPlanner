using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

/// <summary>Result of changing dependencies; without errors and a cycle the change is saved.</summary>
/// <param name="Errors">Errors in the request.</param>
/// <param name="Cycle">Blocks of the cycle that the change would create; null when there is none.</param>
internal sealed record DependencyChangeOutcome(IReadOnlyList<RequestError> Errors, IReadOnlyList<string>? Cycle);