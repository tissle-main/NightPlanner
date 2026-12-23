namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record WeatherUpdateResponse(
    Guid UpdateId,
    int SiteId,
    string Status,
    int Attempts,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    WeatherUpdateError? Error,
    WeatherUpdateResult? Result
);