namespace NightPlanner.Api.Features.Notifications;

internal sealed record NotificationResponse(long Id, string Kind, int ProgramId, int SeriesId, string Message, DateTimeOffset CreatedAt);