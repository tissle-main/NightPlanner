namespace NightPlanner.Api.Persistence;

internal sealed class Notification(
    string recipientId,
    NotificationKind kind,
    int programId,
    int seriesId,
    string message,
    DateTimeOffset createdAt
)
{
    #region Static
    public const int MessageMaxLength = 500;
    #endregion

    #region Instance
    public long Id { get; private set; }
    public string RecipientId { get; private set; } = recipientId;
    public NotificationKind Kind { get; private set; } = kind;
    public int ProgramId { get; private set; } = programId;
    public int SeriesId { get; private set; } = seriesId;
    public string Message { get; private set; } = message;
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    #endregion
}