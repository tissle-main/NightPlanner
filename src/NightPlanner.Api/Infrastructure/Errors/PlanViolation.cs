namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Violation of a planning rule in a response.</summary>
/// <param name="Rule">Code of the broken rule.</param>
/// <param name="ObId">Block whose assignment breaks the rule.</param>
/// <param name="ConflictsWith">Other block of the conflict; null when there is none.</param>
/// <param name="Message">Explanation for the user.</param>
internal sealed record PlanViolation(string Rule, int ObId, int? ConflictsWith, string Message);