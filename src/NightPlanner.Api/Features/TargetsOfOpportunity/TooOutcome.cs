using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal sealed record TooOutcome(TooResponse? Created, IReadOnlyList<TelescopeRejection> Rejections);