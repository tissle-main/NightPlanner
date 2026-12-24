namespace NightPlanner.Api.Features.Series;

internal sealed record SeriesInstanceResponse(int ObId, int Index, DateOnly FirstNight, DateOnly LastNight, string Status);