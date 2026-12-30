namespace NightPlanner.Planning.Forecasting;

/// <summary>Block that will probably lose its last chance to be observed within the horizon.</summary>
/// <param name="BlockId">Block at risk.</param>
/// <param name="ProgramId">Program of the block.</param>
/// <param name="LatestStart">Latest allowed start; null when it is not limited.</param>
/// <param name="SeriesId">Series of the block; null for a separate block.</param>
/// <param name="LastNight">Last night of a series instance; null for a separate block.</param>
public sealed record BlockAtRisk(int BlockId, int ProgramId, DateTimeOffset? LatestStart, int? SeriesId, DateOnly? LastNight);