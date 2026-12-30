namespace NightPlanner.Domain.Plans;

/// <summary>Immutable copy of an assignment.</summary>
/// <param name="ObservationBlockId">Assigned block.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Planned start, UTC.</param>
/// <param name="End">Planned end, UTC, exclusive.</param>
public sealed record PlanVersionAssignment(int ObservationBlockId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);