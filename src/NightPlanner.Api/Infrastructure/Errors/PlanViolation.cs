namespace NightPlanner.Api.Infrastructure.Errors;

internal sealed record PlanViolation(string Rule, int ObId, int? ConflictsWith, string Message);