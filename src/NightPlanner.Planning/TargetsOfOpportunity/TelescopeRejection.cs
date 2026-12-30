namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Telescope that cannot take a target of opportunity.</summary>
/// <param name="NightDate">Date of the night; null when no night suits the window.</param>
/// <param name="TelescopeId">Rejected telescope.</param>
/// <param name="Reason">Code of the reason.</param>
public sealed record TelescopeRejection(DateOnly? NightDate, int TelescopeId, string Reason);