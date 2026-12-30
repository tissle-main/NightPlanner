using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Auth;

/// <summary>List of the demo users.</summary>
internal static class DemoUsers
{
    /// <summary>All the demo users, at least one for each role.</summary>
    public static readonly IReadOnlyList<DemoUser> All =
    [
        new("planner", Roles.Planner),
        new("pi-01", Roles.PrincipalInvestigator),
        new("pi-02", Roles.PrincipalInvestigator),
        new("pi-03", Roles.PrincipalInvestigator),
        new("operator", Roles.Operator),
        new("analyst", Roles.Analyst),
    ];
}