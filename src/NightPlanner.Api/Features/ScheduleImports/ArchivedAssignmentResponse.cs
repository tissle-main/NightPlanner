namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Archived observation in a response.</summary>
/// <param name="ObId">Observed block.</param>
/// <param name="TelescopeId">Telescope that made the observation.</param>
/// <param name="InstrumentId">Instrument that made the observation.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
internal sealed record ArchivedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);