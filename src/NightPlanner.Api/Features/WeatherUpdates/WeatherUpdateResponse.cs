namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>State of a weather update.</summary>
/// <param name="UpdateId">Identifier of the update.</param>
/// <param name="SiteId">Site of the forecast.</param>
/// <param name="Status">Current status.</param>
/// <param name="Attempts">Number of attempts to process it.</param>
/// <param name="ReceivedAt">Moment when it was accepted.</param>
/// <param name="StartedAt">Start of the last attempt; null before the first one.</param>
/// <param name="FinishedAt">End of the processing; null while it is not finished.</param>
/// <param name="Error">Error of a failed update.</param>
/// <param name="Result">Result of a processed update.</param>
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