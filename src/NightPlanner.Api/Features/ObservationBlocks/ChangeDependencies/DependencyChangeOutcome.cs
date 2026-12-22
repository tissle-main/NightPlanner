using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

internal sealed record DependencyChangeOutcome(IReadOnlyList<RequestError> Errors, IReadOnlyList<string>? Cycle);