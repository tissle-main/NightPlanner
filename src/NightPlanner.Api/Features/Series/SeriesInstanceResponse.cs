namespace NightPlanner.Api.Features.Series;

/// <summary>Instance of a series in a response.</summary>
/// <param name="ObId">Observation block of the instance.</param>
/// <param name="Index">Zero-based position in the series.</param>
/// <param name="FirstNight">First night on which it can be observed.</param>
/// <param name="LastNight">Last night on which it can be observed.</param>
/// <param name="Status">Current status of the block.</param>
internal sealed record SeriesInstanceResponse(int ObId, int Index, DateOnly FirstNight, DateOnly LastNight, string Status);