using System.Security.Claims;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Infrastructure.Idempotency;

/// <summary>Request with an idempotency key.</summary>
/// <param name="UserId">User who sent it; different users can use the same key.</param>
/// <param name="Key">Key chosen by the client.</param>
/// <param name="Request">Description of the operation, by which reuse of the key for another one is detected.</param>
internal sealed record IdempotentRequest(string UserId, string Key, string Request)
{
    #region Static
    /// <summary>Name of the header with the key.</summary>
    public const string HeaderName = "Idempotency-Key";

    /// <summary>Tells whether the key can be used; it is not required.</summary>
    /// <param name="key">Key from the request; null when it is not given.</param>
    /// <returns><c>true</c> if the key can be used; otherwise, <c>false</c>.</returns>
    public static bool IsValidKey(string? key)
    {
        return key is null || (!string.IsNullOrWhiteSpace(key) && key.Length <= IdempotencyRecord.KeyMaxLength);
    }

    /// <summary>Creates a request, or returns null when there is no key.</summary>
    /// <param name="key">Key from the request; null when it is not given.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="request">Description of the operation, by which reuse of the key for another one is detected.</param>
    /// <returns>The request, or null when there is no key.</returns>
    public static IdempotentRequest? From(string? key, ClaimsPrincipal user, string request)
    {
        if(key is null)
        {
            return null;
        }
        return new IdempotentRequest(user.RequireUserId(), key, request);
    }
    #endregion
}