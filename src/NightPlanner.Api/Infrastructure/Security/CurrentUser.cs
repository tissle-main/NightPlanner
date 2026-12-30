using System.Security.Claims;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Access to the user of a request.</summary>
internal static class CurrentUser
{
    /// <summary>Returns the identifier of the user or throws when the token has none.</summary>
    /// <param name="user">Authenticated user of the request.</param>
    /// <returns>The identifier of the user.</returns>
    /// <exception cref="InvalidOperationException">The token has no user identifier.</exception>
    public static string RequireUserId(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ApiClaims.UserId) ?? throw new InvalidOperationException("The token has no user identifier.");
    }
}