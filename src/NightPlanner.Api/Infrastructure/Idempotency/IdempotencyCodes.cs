namespace NightPlanner.Api.Infrastructure.Idempotency;

/// <summary>Error codes of idempotent requests.</summary>
internal static class IdempotencyCodes
{
    /// <summary>The idempotency key is blank or too long.</summary>
    public const string KeyInvalid = "idempotency_key_invalid";

    /// <summary>The key was already used for another request.</summary>
    public const string KeyReused = "idempotency_key_reused";
}