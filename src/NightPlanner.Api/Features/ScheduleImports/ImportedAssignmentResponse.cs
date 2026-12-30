namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Imported record in a response.</summary>
/// <param name="Index">Zero-based position in the file.</param>
/// <param name="ObId">Observed block.</param>
/// <param name="TelescopeId">Telescope that made the observation.</param>
/// <param name="InstrumentId">Instrument that made the observation.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
internal sealed record ImportedAssignmentResponse(
    int Index,
    int ObId,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End
);