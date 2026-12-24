namespace NightPlanner.Planning.Forecasting;

public sealed record BlockAtRisk(int BlockId, int ProgramId, DateTimeOffset? LatestStart, int? SeriesId, DateOnly? LastNight);