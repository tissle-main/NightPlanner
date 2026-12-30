namespace NightPlanner.Api.Persistence;

/// <summary>Message to a user about an event in their program.</summary>
/// <param name="recipientId">User who receives the message.</param>
/// <param name="kind">What happened.</param>
/// <param name="programId">Program concerned.</param>
/// <param name="seriesId">Series concerned.</param>
/// <param name="message">Text for the user.</param>
/// <param name="createdAt">Moment when the notification was created.</param>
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
    /// <summary>Longest message, in characters.</summary>
    public const int MessageMaxLength = 500;
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public long Id { get; private set; }

    /// <summary>User who receives the message.</summary>
    public string RecipientId { get; private set; } = recipientId;

    /// <summary>What happened.</summary>
    public NotificationKind Kind { get; private set; } = kind;

    /// <summary>Program concerned.</summary>
    public int ProgramId { get; private set; } = programId;

    /// <summary>Series concerned.</summary>
    public int SeriesId { get; private set; } = seriesId;

    /// <summary>Text for the user.</summary>
    public string Message { get; private set; } = message;

    /// <summary>Moment when the notification was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    #endregion
}