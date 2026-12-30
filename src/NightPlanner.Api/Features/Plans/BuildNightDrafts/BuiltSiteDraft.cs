using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Saved draft of one site.</summary>
/// <param name="PlanId">Identifier of the plan.</param>
/// <param name="PlanValue">Value of the plan.</param>
/// <param name="Optimization">Effect of the order optimization; null when it was not requested.</param>
internal sealed record BuiltSiteDraft(Guid PlanId, decimal PlanValue, OrderOptimization? Optimization);