namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastAssignmentResponse(
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool Published
);