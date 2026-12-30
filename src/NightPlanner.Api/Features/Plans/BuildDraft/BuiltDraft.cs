using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

/// <summary>Saved draft with the facts about its calculation.</summary>
/// <param name="PlanId">Identifier of the plan.</param>
/// <param name="Elapsed">Time of the calculation.</param>
/// <param name="Optimization">Effect of the order optimization; null when it was not requested.</param>
internal sealed record BuiltDraft(Guid PlanId, TimeSpan Elapsed, OrderOptimization? Optimization);