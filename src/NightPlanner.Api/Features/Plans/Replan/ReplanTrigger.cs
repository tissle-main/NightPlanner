using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Event that makes plans change.</summary>
/// <param name="Rule">Code of the rule that the plans may break now.</param>
/// <param name="Reason">Reason given to the removed blocks.</param>
/// <param name="Cause">Cause recorded in the new versions.</param>
/// <param name="AuthorId">User who caused the change; null when the system did.</param>
internal sealed record ReplanTrigger(string Rule, ReturnReason Reason, PlanVersionCause Cause, string? AuthorId);