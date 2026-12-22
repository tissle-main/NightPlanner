namespace NightPlanner.Api.Persistence;

internal sealed class IdempotencyRecord(string userId, string key, string request, DateTimeOffset createdAt)
{
    #region Static
    public const int KeyMaxLength = 128;
    public const int RequestMaxLength = 256;
    #endregion

    #region Instance
    public string UserId { get; private set; } = userId;
    public string Key { get; private set; } = key;
    public string Request { get; private set; } = request;
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    public string? Response { get; private set; }
    #endregion
}