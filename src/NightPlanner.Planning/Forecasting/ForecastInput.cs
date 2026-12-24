namespace NightPlanner.Planning.Forecasting;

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