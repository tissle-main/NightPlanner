namespace NightPlanner.Planning.Forecasting;

/// <summary>Program that takes part in a forecast.</summary>
/// <param name="Id">Identifier of the program.</param>
/// <param name="AllocatedMinutes">Total quota, in minutes.</param>
public sealed record ForecastProgram(int Id, int AllocatedMinutes);