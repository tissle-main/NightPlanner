using System.Security.Claims;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Infrastructure.Idempotency;

internal sealed record IdempotentRequest(string UserId, string Key, string Request)
{
    #region Static
    public const string HeaderName = "Idempotency-Key";

    public static bool IsValidKey(string? key)
    {
        return key is null || (!string.IsNullOrWhiteSpace(key) && key.Length <= IdempotencyRecord.KeyMaxLength);
    }
    public static IdempotentRequest? From(string? key, ClaimsPrincipal user, string request)
    {
        if(key is null)
        {
            return null;
        }
        string userId = user.FindFirstValue(ApiClaims.UserId) ?? throw new InvalidOperationException("The token has no user identifier.");
        return new IdempotentRequest(userId, key, request);
    }
    #endregion
}