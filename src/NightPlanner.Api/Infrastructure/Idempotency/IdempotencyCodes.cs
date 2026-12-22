namespace NightPlanner.Api.Infrastructure.Idempotency;

internal static class IdempotencyCodes
{
    public const string KeyInvalid = "idempotency_key_invalid";
    public const string KeyReused = "idempotency_key_reused";
}