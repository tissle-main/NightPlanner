using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Replan;

internal sealed record ReplanTrigger(string Rule, ReturnReason Reason, PlanVersionCause Cause, string? AuthorId);