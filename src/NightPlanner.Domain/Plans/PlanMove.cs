namespace NightPlanner.Domain.Plans;

public sealed record PlanMove(PlanVersionAssignment From, PlanVersionAssignment To);