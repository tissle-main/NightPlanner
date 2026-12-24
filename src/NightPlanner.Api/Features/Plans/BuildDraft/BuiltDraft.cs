using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

internal sealed record BuiltDraft(Guid PlanId, TimeSpan Elapsed, OrderOptimization? Optimization);