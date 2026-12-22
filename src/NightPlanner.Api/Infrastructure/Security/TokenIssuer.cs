using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

internal sealed class TokenIssuer(JwtSigningKey thisSigningKey, IOptions<AuthOptions> thisOptions, TimeProvider thisTimeProvider)
{
    #region Static
    public const string Issuer = "nightplanner";
    public const string Audience = "nightplanner-api";
    #endregion

    #region Instance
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