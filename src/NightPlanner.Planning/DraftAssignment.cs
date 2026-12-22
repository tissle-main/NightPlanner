namespace NightPlanner.Planning;

public sealed record DraftAssignment(int BlockId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);