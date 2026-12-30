namespace NightPlanner.Planning.Forecasting;

/// <summary>Everything a forecast is calculated from.</summary>
/// <param name="From">First night of the horizon.</param>
/// <param name="To">Last night of the horizon, inclusive.</param>
/// <param name="Now">Moment the forecast is made for.</param>
/// <param name="Fairness">Whether programs that lag behind their share get a bonus.</param>
/// <param name="Strategy">Name of the planning strategy.</param>
/// <param name="Nights">Nights of all the sites.</param>
/// <param name="Programs">Programs with their quotas.</param>
/// <param name="Series">Series with the number of missed instances.</param>
public sealed record ForecastInput(
    DateOnly From,
    DateOnly To,
    DateTimeOffset Now,
    bool Fairness,
    string Strategy,
    IReadOnlyList<ForecastNight> Nights,
    IReadOnlyList<ForecastProgram> Programs,
    IReadOnlyList<ForecastSeries> Series
);