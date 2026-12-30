namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Error of a failed weather update.</summary>
/// <param name="Code">Machine-readable code.</param>
/// <param name="Message">Explanation for the user.</param>
internal sealed record WeatherUpdateError(string Code, string Message);