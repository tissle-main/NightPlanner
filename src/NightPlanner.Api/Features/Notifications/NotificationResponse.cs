namespace NightPlanner.Api.Features.Notifications;

/// <summary>Notification in a response.</summary>
/// <param name="Id">Identifier of the notification.</param>
/// <param name="Kind">What happened.</param>
/// <param name="ProgramId">Program concerned.</param>
/// <param name="SeriesId">Series concerned.</param>
/// <param name="Message">Text for the user.</param>
/// <param name="CreatedAt">Moment when the notification was created.</param>
internal sealed record NotificationResponse(long Id, string Kind, int ProgramId, int SeriesId, string Message, DateTimeOffset CreatedAt);