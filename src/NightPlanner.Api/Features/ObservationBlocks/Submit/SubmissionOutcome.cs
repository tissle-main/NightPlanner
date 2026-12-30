using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Result of a submission; with any error nothing is saved.</summary>
/// <param name="Submitted">Saved blocks.</param>
/// <param name="Errors">Errors in the request.</param>
internal sealed record SubmissionOutcome(IReadOnlyList<SubmittedObservationBlock> Submitted, IReadOnlyList<RequestError> Errors);