using System.Security.Claims;

namespace NightPlanner.Api.Infrastructure.Security;

internal static class CurrentUser
{
    public static string RequireUserId(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ApiClaims.UserId) ?? throw new InvalidOperationException("The token has no user identifier.");
    }
}