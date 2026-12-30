using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Issues access tokens.</summary>
/// <param name="thisSigningKey">Key that signs and validates tokens.</param>
/// <param name="thisOptions">Settings of authentication.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
internal sealed class TokenIssuer(JwtSigningKey thisSigningKey, IOptions<AuthOptions> thisOptions, TimeProvider thisTimeProvider)
{
    #region Static
    /// <summary>Name of the issuer in the tokens.</summary>
    public const string Issuer = "nightplanner";

    /// <summary>Name of the service the tokens are for.</summary>
    public const string Audience = "nightplanner-api";
    #endregion

    #region Instance
    /// <summary>Issues a token with the identifier and role of the user.</summary>
    /// <param name="userId">Identifier of the user who gets the token.</param>
    /// <param name="role">Role of the user.</param>
    /// <returns>The issued token with the moment of its expiry.</returns>
    public AccessToken Issue(string userId, string role)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        DateTimeOffset expiresAt = now.AddMinutes(thisOptions.Value.TokenLifetimeMinutes);
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>()
            {
                [ApiClaims.UserId] = userId,
                [ApiClaims.Role] = role,
            },
            SigningCredentials = new SigningCredentials(thisSigningKey.Key, SecurityAlgorithms.HmacSha256),
        };
        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
    #endregion
}