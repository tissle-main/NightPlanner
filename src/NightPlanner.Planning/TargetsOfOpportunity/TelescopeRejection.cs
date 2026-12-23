namespace NightPlanner.Planning.TargetsOfOpportunity;

public sealed record TelescopeRejection(DateOnly? NightDate, int TelescopeId, string Reason);