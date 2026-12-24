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
    public int LastVersion { get; private set; }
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
    private PlanVersion CreateVersion(PlanVersionCause cause, string? authorId, DateTimeOffset createdAt, int? restoredNumber = null)
    {
        LastVersion++;
        return PlanVersion.Of(this, cause, authorId, createdAt, restoredNumber);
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
    public void RequireTelescopeFree(int observationBlockId, IReadOnlySet<int> runningBlockIds)
    {
        int telescopeId = AssignmentOf(observationBlockId).TelescopeId;
        Assignment? running = this.assignments.Find(
            a => a.TelescopeId == telescopeId && a.ObservationBlockId != observationBlockId && runningBlockIds.Contains(a.ObservationBlockId)
        );
        if(running is not null)
        {
            throw new DomainException(
                code: ErrorCodes.TelescopeBusy,
                message: $"Telescope {telescopeId} is still observing block {running.ObservationBlockId}.",
                kind: DomainErrorKind.Conflict
            );
        }
    }
    public void RequirePublished()
    {
        RequireOpen();
        RequireStatus("change", NightPlanStatus.Published);
    }
    public IReadOnlyList<PlanVersionAssignment> CopyAssignments()
    {
        IEnumerable<PlanVersionAssignment> copies = this.assignments.Select(
            a => new PlanVersionAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)
        );
        return copies.OrderBy(a => a.ObservationBlockId).ToList();
    }
    public PlanVersion Publish(DateTimeOffset publishedAt, string? authorId = null)
    {
        RequireStatus("publish", NightPlanStatus.Draft);
        PublishedAt = Guard.UtcMinute(publishedAt, nameof(publishedAt));
        Status = NightPlanStatus.Published;
        return CreateVersion(PlanVersionCause.Publication, authorId, publishedAt);
    }
    public PlanVersion? RecordChange(
        IReadOnlyList<PlanVersionAssignment> before,
        PlanVersionCause cause,
        string? authorId,
        DateTimeOffset changedAt
    )
    {
        RequirePublished();
        PlanDiff diff = PlanDiff.Between(before, CopyAssignments());
        return diff.IsEmpty ? null : CreateVersion(cause, authorId, changedAt);
    }
    public PlanVersion RecordRollback(int restoredNumber, string authorId, DateTimeOffset changedAt)
    {
        //Also without a difference: the rollback itself has to be visible in the history.
        RequirePublished();
        return CreateVersion(PlanVersionCause.Rollback, authorId, changedAt, restoredNumber);
    }
    public void Close(DateTimeOffset closedAt)
    {
        RequireStatus("close", NightPlanStatus.Published);
        ClosedAt = Guard.UtcMinute(closedAt, nameof(closedAt));
        Status = NightPlanStatus.Closed;
    }
    #endregion
}