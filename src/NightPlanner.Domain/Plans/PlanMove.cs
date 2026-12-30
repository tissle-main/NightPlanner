namespace NightPlanner.Domain.Plans;

/// <summary>Changed place of a block that is in both compared sets.</summary>
/// <param name="From">Previous assignment.</param>
/// <param name="To">New assignment.</param>
public sealed record PlanMove(PlanVersionAssignment From, PlanVersionAssignment To);