namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record WeatherUpdateResult(IReadOnlyList<ReplannedNightResponse> Nights);