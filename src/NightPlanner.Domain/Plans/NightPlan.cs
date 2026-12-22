using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

public sealed class NightPlan(int nightId, DateTimeOffset createdAt, string? strategy = null)
{
    #region Static
    public const int StrategyMaxLength = 32;

    private static string? RequireStrategy(string? strategy)
    {
        return strategy is null ? null : Guard.Text(strategy, StrategyMaxLength, ErrorCodes.PlanStrategyInvalid, "Strategy");
    }
    #endregion

    #region Instance
    private readonly List<Assignment> assignments = [];

    public Guid Id { get; internal init; } = Guid.CreateVersion7(createdAt);
    public int NightId { get; private set; } = nightId;
    public NightPlanStatus Status { get; private set; } = NightPlanStatus.Draft;
    public DateTimeOffset CreatedAt { get; private set; } = Guard.UtcMinute(createdAt, nameof(createdAt));
    public string? Strategy { get; private set; } = RequireStrategy(strategy);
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
            throw new DomainException(
                code: ErrorCodes.PlanObAlreadyAssigned,
                message: $"Observation block {observationBlockId} is already assigned in plan {Id}.",
                kind: DomainErrorKind.Conflict
            );
        }
        Assignment assignment = new(observationBlockId, telescopeId, instrumentId, start, end);
        this.assignments.Add(assignment);
        return assignment;
    }
    public void Unassign(int observationBlockId)
    {
        RequireOpen();
        this.assignments.Remove(AssignmentOf(observationBlockId));
    }
    public void Move(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        RequireOpen();
        AssignmentOf(observationBlockId).MoveTo(telescopeId, instrumentId, start, end);
    }
    public Assignment AssignmentOf(int observationBlockId)
    {
        return this.assignments.Find(a => a.ObservationBlockId == observationBlockId) ?? throw new DomainException(
            code: ErrorCodes.PlanAssignmentNotFound,
            message: $"Observation block {observationBlockId} is not assigned in plan {Id}.",
            kind: DomainErrorKind.NotFound
        );
    }
    public bool HasAssignmentFor(int observationBlockId)
    {
        return this.assignments.Exists(a => a.ObservationBlockId == observationBlockId);
    }
    public void RequirePublished()
    {
        RequireOpen();
        RequireStatus("change", NightPlanStatus.Published);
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
    #endregion
}