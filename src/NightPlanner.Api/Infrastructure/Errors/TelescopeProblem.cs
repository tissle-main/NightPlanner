namespace NightPlanner.Api.Infrastructure.Errors;

internal sealed record TelescopeProblem(int TelescopeId, DateOnly? Night, string Reason);