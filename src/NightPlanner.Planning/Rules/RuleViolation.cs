namespace NightPlanner.Planning.Rules;

internal sealed record RuleViolation(string Rule, int BlockId, int? ConflictsWith, string Message);