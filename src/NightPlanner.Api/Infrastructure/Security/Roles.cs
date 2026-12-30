namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Roles of the users.</summary>
internal static class Roles
{
    /// <summary>Leads programs and submits their blocks.</summary>
    public const string PrincipalInvestigator = "PrincipalInvestigator";

    /// <summary>Builds, publishes and changes plans.</summary>
    public const string Planner = "Planner";

    /// <summary>Reports the progress of observations and the conditions at the sites.</summary>
    public const string Operator = "Operator";

    /// <summary>Reads the reports.</summary>
    public const string Analyst = "Analyst";
}