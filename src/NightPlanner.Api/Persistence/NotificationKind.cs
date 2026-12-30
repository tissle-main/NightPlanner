namespace NightPlanner.Api.Persistence;

/// <summary>Event that a user is notified about.</summary>
internal enum NotificationKind
{
    /// <summary>Too many instances of a series were missed.</summary>
    SeriesFailed,
}