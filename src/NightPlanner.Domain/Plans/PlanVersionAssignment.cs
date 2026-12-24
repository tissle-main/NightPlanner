namespace NightPlanner.Domain.Plans;

public sealed record PlanVersionAssignment(int ObservationBlockId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);