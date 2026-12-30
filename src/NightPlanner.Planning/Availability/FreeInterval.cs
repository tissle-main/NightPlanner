namespace NightPlanner.Planning.Availability;

/// <summary>Free time of an instrument on a telescope.</summary>
/// <param name="TelescopeId">Free telescope.</param>
/// <param name="InstrumentId">Instrument installed on it.</param>
/// <param name="Start">Start of the free time, UTC.</param>
/// <param name="End">End of the free time, UTC, exclusive.</param>
public sealed record FreeInterval(int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);