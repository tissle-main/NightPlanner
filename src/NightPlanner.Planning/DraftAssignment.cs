namespace NightPlanner.Planning;

/// <summary>Proposed place of a block in a plan.</summary>
/// <param name="BlockId">Assigned block.</param>
/// <param name="TelescopeId">Telescope that makes the observation.</param>
/// <param name="InstrumentId">Instrument that makes the observation.</param>
/// <param name="Start">Start of the observation, UTC.</param>
/// <param name="End">End of the observation, UTC, exclusive.</param>
public sealed record DraftAssignment(int BlockId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);