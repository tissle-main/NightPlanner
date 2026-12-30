namespace NightPlanner.Planning.Forecasting;

/// <summary>State of a series during a forecast.</summary>
/// <param name="Id">Identifier of the series.</param>
/// <param name="InstanceCount">Number of instances.</param>
/// <param name="MissedCount">Number of missed instances.</param>
public sealed record ForecastSeries(int Id, int InstanceCount, int MissedCount);