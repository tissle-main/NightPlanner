using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Result of placing a target of opportunity.</summary>
/// <param name="Created">Placed target; null when there is no place.</param>
/// <param name="Rejections">Telescopes that could not take it, with the reasons.</param>
internal sealed record TooOutcome(TooResponse? Created, IReadOnlyList<TelescopeRejection> Rejections);