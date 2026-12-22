using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Auth;

internal static class DemoUsers
{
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