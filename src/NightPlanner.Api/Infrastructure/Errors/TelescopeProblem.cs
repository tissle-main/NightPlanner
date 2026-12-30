namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Reason why a telescope cannot take a target of opportunity.</summary>
/// <param name="TelescopeId">Rejected telescope.</param>
/// <param name="Night">Date of the night; null when no night suits the window.</param>
/// <param name="Reason">Code of the reason.</param>
internal sealed record TelescopeProblem(int TelescopeId, DateOnly? Night, string Reason);