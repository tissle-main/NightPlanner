using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

/// <summary>Assignment of observation blocks to the telescopes of a site for one night.</summary>
/// <remarks>Feasibility rules I1–I14 live in NightPlanner.Planning; the plan guards only its own state.</remarks>
public sealed class NightPlan(int nightId, DateTimeOffset createdAt)
{
    private readonly List<Assignment> assignments = [];

    public Guid Id { get; private set; } = Guid.CreateVersion7(createdAt);
    public int NightId { get; private set; } = nightId;
    public NightPlanStatus Status { get; private set; } = NightPlanStatus.Draft;
    public DateTimeOffset CreatedAt { get; private set; } = Guard.UtcMinute(createdAt, nameof(createdAt));
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public IReadOnlyList<Assignment> Assignments
    {
        get => this.assignments;
    }

    private void RequireStatus(string action, NightPlanStatus allowed)
    {
        if(Status != allowed)
        {
            throw new DomainException(ErrorCodes.PlanInvalidTransition, $"Cannot {action} plan {Id} in status {Status}.", DomainErrorKind.Conflict);
        }
    }
    private void RequireOpen()
    {
        if(Status == NightPlanStatus.Closed)
        {
            throw new DomainException(ErrorCodes.PlanClosed, $"Plan {Id} is closed.", DomainErrorKind.Conflict);
        }
    }

    public Assignment Assign(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        RequireOpen();
        if(HasAssignmentFor(observationBlockId))
        {
            throw new DomainException(ErrorCodes.PlanObAlreadyAssigned, $"Observation block {observationBlockId} is already assigned in plan {Id}.", DomainErrorKind.Conflict);
        }
        Assignment assignment = new(observationBlockId, telescopeId, instrumentId, start, end);
        this.assignments.Add(assignment);
        return assignment;
    }
    public void Unassign(int observationBlockId)
    {
        RequireOpen();
        int removed = this.assignments.RemoveAll(a => a.ObservationBlockId == observationBlockId);
        if(removed == 0)
        {
            throw new DomainException(ErrorCodes.PlanAssignmentNotFound, $"Observation block {observationBlockId} is not assigned in plan {Id}.", DomainErrorKind.NotFound);
        }
    }
    public bool HasAssignmentFor(int observationBlockId)
    {
        return this.assignments.Exists(a => a.ObservationBlockId == observationBlockId);
    }
    public void Publish(DateTimeOffset publishedAt)
    {
        RequireStatus("publish", NightPlanStatus.Draft);
        PublishedAt = Guard.UtcMinute(publishedAt, nameof(publishedAt));
        Status = NightPlanStatus.Published;
    }
    public void Close(DateTimeOffset closedAt)
    {
        RequireStatus("close", NightPlanStatus.Published);
        ClosedAt = Guard.UtcMinute(closedAt, nameof(closedAt));
        Status = NightPlanStatus.Closed;
    }
}