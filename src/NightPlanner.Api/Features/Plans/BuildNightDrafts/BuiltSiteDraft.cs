using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

internal sealed record BuiltSiteDraft(Guid PlanId, decimal PlanValue, OrderOptimization? Optimization);