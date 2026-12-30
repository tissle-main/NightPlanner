namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Names of the claims in a token.</summary>
internal static class ApiClaims
{
    /// <summary>Identifier of the user.</summary>
    public const string UserId = "sub";

    /// <summary>Role of the user.</summary>
    public const string Role = "role";
}