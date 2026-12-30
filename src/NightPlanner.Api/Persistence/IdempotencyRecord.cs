namespace NightPlanner.Api.Persistence;

/// <summary>Stored response of a request with an idempotency key.</summary>
/// <param name="userId">User who sent the request.</param>
/// <param name="key">Key chosen by the client.</param>
/// <param name="request">Description of the operation.</param>
/// <param name="createdAt">Moment of the first request.</param>
internal sealed class IdempotencyRecord(string userId, string key, string request, DateTimeOffset createdAt)
{
    #region Static
    /// <summary>Longest key, in characters.</summary>
    public const int KeyMaxLength = 128;

    /// <summary>Longest description of a request, in characters.</summary>
    public const int RequestMaxLength = 256;
    #endregion

    #region Instance
    /// <summary>User who sent the request.</summary>
    public string UserId { get; private set; } = userId;

    /// <summary>Key chosen by the client.</summary>
    public string Key { get; private set; } = key;

    /// <summary>Description of the operation.</summary>
    public string Request { get; private set; } = request;

    /// <summary>Moment of the first request.</summary>
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    /// <summary>Response in JSON; null until the request is completed.</summary>
    public string? Response { get; private set; }
    #endregion
}