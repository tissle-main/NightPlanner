using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal sealed record SubmissionOutcome(IReadOnlyList<SubmittedObservationBlock> Submitted, IReadOnlyList<RequestError> Errors);