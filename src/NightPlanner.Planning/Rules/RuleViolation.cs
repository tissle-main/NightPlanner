namespace NightPlanner.Planning.Rules;

public sealed record RuleViolation(string Rule, int BlockId, int? ConflictsWith, string Message);