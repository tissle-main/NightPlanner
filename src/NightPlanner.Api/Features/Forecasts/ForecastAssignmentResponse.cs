namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Assignment in a forecast.</summary>
/// <param name="ObId">Assigned observation block.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
/// <param name="Published">Whether the assignment comes from a published plan.</param>
internal sealed record ForecastAssignmentResponse(
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool Published
);