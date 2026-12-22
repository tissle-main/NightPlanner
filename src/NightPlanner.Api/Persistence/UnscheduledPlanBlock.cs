namespace NightPlanner.Api.Persistence;

internal sealed class UnscheduledPlanBlock(Guid planId, int observationBlockId, string reason)
{
    public Guid PlanId { get; private set; } = planId;
    public int ObservationBlockId { get; private set; } = observationBlockId;
    public string Reason { get; private set; } = reason;
}