namespace NightPlanner.Api.Persistence;

/// <summary>Block that did not get into a plan.</summary>
/// <param name="planId">Plan the block did not get into.</param>
/// <param name="observationBlockId">Block without a place.</param>
/// <param name="reason">Code of the reason.</param>
internal sealed class UnscheduledPlanBlock(Guid planId, int observationBlockId, string reason)
{
    /// <summary>Plan the block did not get into.</summary>
    public Guid PlanId { get; private set; } = planId;

    /// <summary>Block without a place.</summary>
    public int ObservationBlockId { get; private set; } = observationBlockId;

    /// <summary>Code of the reason.</summary>
    public string Reason { get; private set; } = reason;
}