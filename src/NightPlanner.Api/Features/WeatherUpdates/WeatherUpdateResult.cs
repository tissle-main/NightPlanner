using NightPlanner.Api.Features.Plans.Replan;

namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Result of processing a weather update.</summary>
/// <param name="Nights">Nights whose plans were checked, with the changes.</param>
internal sealed record WeatherUpdateResult(IReadOnlyList<ReplannedNightResponse> Nights);