namespace NightPlanner.Planning.Rules;

/// <summary>Violation of a rule by an assignment.</summary>
/// <param name="Rule">Code of the broken rule.</param>
/// <param name="BlockId">Block whose assignment breaks the rule.</param>
/// <param name="ConflictsWith">Other block of the conflict; null when the rule concerns a single assignment.</param>
/// <param name="Message">Explanation for the user.</param>
public sealed record RuleViolation(string Rule, int BlockId, int? ConflictsWith, string Message);