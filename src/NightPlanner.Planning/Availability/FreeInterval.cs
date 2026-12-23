namespace NightPlanner.Planning.Availability;

public sealed record FreeInterval(int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);