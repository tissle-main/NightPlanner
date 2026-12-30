using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

/// <summary>Plan of one site for one night.</summary>
/// <param name="nightId">Night the plan is for.</param>
/// <param name="createdAt">Moment when the draft was created.</param>
/// <param name="strategy">Strategy that built the plan; null when it is unknown.</param>
/// <remarks>The plan guards its own state and history; whether the assignments can be observed is checked by the planning rules.</remarks>
public sealed class NightPlan(int nightId, DateTimeOffset createdAt, string? strategy = null)
{
    #region Static
    /// <summary>Longest strategy name, in characters.</summary>
    public const int StrategyMaxLength = 32;

    /// <summary>Requires a non-blank name of limited length when a strategy is given.</summary>
    /// <param name="strategy">Name to check; null when the strategy is unknown.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The name is blank or too long.</exception>
    private static string? RequireStrategy(string? strategy)
    {
        return strategy is null ? null : Guard.Text(strategy, StrategyMaxLength, ErrorCodes.PlanStrategyInvalid, "Strategy");
    }
    #endregion

    #region Instance
    /// <summary>Assignments of the plan.</summary>
    private readonly List<Assignment> assignments = [];

    /// <summary>Identifier generated from the creation time, so that newer plans sort later.</summary>
    public Guid Id { get; internal init; } = Guid.CreateVersion7(createdAt);

    /// <summary>Night the plan is for.</summary>
    public int NightId { get; private set; } = nightId;

    /// <summary>Current stage of the plan.</summary>
    public NightPlanStatus Status { get; private set; } = NightPlanStatus.Draft;

    /// <summary>Moment when the draft was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; } = Guard.UtcMinute(createdAt, nameof(createdAt));

    /// <summary>Strategy that built the plan; null when it is unknown.</summary>
    public string? Strategy { get; private set; } = RequireStrategy(strategy);

    /// <summary>Moment of publication; null for a draft.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>Moment when the plan was closed; null while it is open.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Number of the latest version; zero before publication.</summary>
    public int LastVersion { get; private set; }

    /// <summary>Assignments of the plan.</summary>
    public IReadOnlyList<Assignment> Assignments
    {
        get => this.assignments;
    }

    /// <summary>Throws unless the plan has the allowed status.</summary>
    /// <param name="action">Name of the action for the error message.</param>
    /// <param name="allowed">Status in which the action is possible.</param>
    /// <exception cref="DomainException">The plan is in another status.</exception>
    private void RequireStatus(string action, NightPlanStatus allowed)
    {
        if(Status != allowed)
        {
            throw new DomainException(ErrorCodes.PlanInvalidTransition, $"Cannot {action} plan {Id} in status {Status}.", DomainErrorKind.Conflict);
        }
    }

    /// <summary>Saves the current assignments as the next version.</summary>
    /// <param name="cause">What led to the change.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <param name="createdAt">Moment of the change, UTC.</param>
    /// <param name="restoredNumber">Number of the version restored by a rollback; null for other changes.</param>
    /// <returns>The new version.</returns>
    private PlanVersion CreateVersion(PlanVersionCause cause, string? authorId, DateTimeOffset createdAt, int? restoredNumber = null)
    {
        LastVersion++;
        return PlanVersion.Of(this, cause, authorId, createdAt, restoredNumber);
    }

    /// <summary>Throws when the plan is closed.</summary>
    /// <exception cref="DomainException">The plan is closed.</exception>
    private void RequireOpen()
    {
        if(Status == NightPlanStatus.Closed)
        {
            throw new DomainException(ErrorCodes.PlanClosed, $"Plan {Id} is closed.", DomainErrorKind.Conflict);
        }
    }

    /// <summary>Adds a block that is not in the plan yet.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="instrumentId">Identifier of the instrument.</param>
    /// <param name="start">Planned start, UTC.</param>
    /// <param name="end">Planned end, UTC, exclusive.</param>
    /// <returns>The new assignment.</returns>
    /// <exception cref="DomainException">The plan is closed, already has the block or gets an interval that is not valid.</exception>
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

    /// <summary>Removes a block from the plan.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <exception cref="DomainException">The plan is closed or does not have the block.</exception>
    public void Unassign(int observationBlockId)
    {
        RequireOpen();
        this.assignments.Remove(AssignmentOf(observationBlockId));
    }

    /// <summary>Moves an assigned block to another place or time.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="telescopeId">New telescope.</param>
    /// <param name="instrumentId">New instrument.</param>
    /// <param name="start">New start, UTC.</param>
    /// <param name="end">New end, UTC, exclusive.</param>
    /// <exception cref="DomainException">The plan is closed, does not have the block or gets an interval that is not valid.</exception>
    public void Move(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        RequireOpen();
        AssignmentOf(observationBlockId).MoveTo(telescopeId, instrumentId, start, end);
    }

    /// <summary>Returns the assignment of a block or throws when there is none.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <returns>The assignment of the block.</returns>
    /// <exception cref="DomainException">The block is not in the plan.</exception>
    public Assignment AssignmentOf(int observationBlockId)
    {
        return this.assignments.Find(a => a.ObservationBlockId == observationBlockId) ?? throw new DomainException(
            code: ErrorCodes.PlanAssignmentNotFound,
            message: $"Observation block {observationBlockId} is not assigned in plan {Id}.",
            kind: DomainErrorKind.NotFound
        );
    }

    /// <summary>Tells whether the block is in the plan.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <returns><c>true</c> if the block is in the plan; otherwise, <c>false</c>.</returns>
    public bool HasAssignmentFor(int observationBlockId)
    {
        return this.assignments.Exists(a => a.ObservationBlockId == observationBlockId);
    }

    /// <summary>Throws when the telescope of the block is still observing another one.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="runningBlockIds">Blocks that are being observed now.</param>
    /// <exception cref="DomainException">The telescope is observing another block, or the block is not in the plan.</exception>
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

    /// <summary>Throws unless the plan is published and open.</summary>
    /// <exception cref="DomainException">The plan is not published.</exception>
    public void RequirePublished()
    {
        RequireOpen();
        RequireStatus("change", NightPlanStatus.Published);
    }

    /// <summary>Returns an immutable copy of the assignments, ordered by block.</summary>
    /// <returns>An immutable copy of the assignments, ordered by block.</returns>
    public IReadOnlyList<PlanVersionAssignment> CopyAssignments()
    {
        IEnumerable<PlanVersionAssignment> copies = this.assignments.Select(
            a => new PlanVersionAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)
        );
        return copies.OrderBy(a => a.ObservationBlockId).ToList();
    }

    /// <summary>Publishes the draft and creates its first version.</summary>
    /// <param name="publishedAt">Moment of publication, UTC.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <returns>The first version of the plan.</returns>
    /// <exception cref="DomainException">The plan is not a draft, or the moment is not a whole UTC minute.</exception>
    public PlanVersion Publish(DateTimeOffset publishedAt, string? authorId = null)
    {
        RequireStatus("publish", NightPlanStatus.Draft);
        PublishedAt = Guard.UtcMinute(publishedAt, nameof(publishedAt));
        Status = NightPlanStatus.Published;
        return CreateVersion(PlanVersionCause.Publication, authorId, publishedAt);
    }

    /// <summary>Creates a version when the assignments differ from the previous ones; otherwise returns null.</summary>
    /// <param name="before">Assignments before the change.</param>
    /// <param name="cause">What led to the change.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <param name="changedAt">Moment of the change, UTC.</param>
    /// <returns>The new version, or null when nothing has changed.</returns>
    /// <exception cref="DomainException">The plan is not published.</exception>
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

    /// <summary>Creates a version for a rollback to an earlier one.</summary>
    /// <param name="restoredNumber">Number of the restored version.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <param name="changedAt">Moment of the change, UTC.</param>
    /// <returns>The new version.</returns>
    /// <exception cref="DomainException">The plan is not published.</exception>
    public PlanVersion RecordRollback(int restoredNumber, string authorId, DateTimeOffset changedAt)
    {
        //Also without a difference: the rollback itself has to be visible in the history.
        RequirePublished();
        return CreateVersion(PlanVersionCause.Rollback, authorId, changedAt, restoredNumber);
    }

    /// <summary>Closes the published plan, after which it cannot change.</summary>
    /// <param name="closedAt">Moment when the plan is closed, UTC.</param>
    /// <exception cref="DomainException">The plan is not published, or the moment is not a whole UTC minute.</exception>
    public void Close(DateTimeOffset closedAt)
    {
        RequireStatus("close", NightPlanStatus.Published);
        ClosedAt = Guard.UtcMinute(closedAt, nameof(closedAt));
        Status = NightPlanStatus.Closed;
    }
    #endregion
}