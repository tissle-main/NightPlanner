using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

/// <summary>Immutable copy of a published plan after one change.</summary>
/// <param name="planId">Plan the version belongs to.</param>
/// <param name="number">Sequential number within the plan, starting from one.</param>
/// <param name="cause">What led to the change.</param>
/// <param name="authorId">User who made the change; null when the system made it.</param>
/// <param name="createdAt">Moment of the change.</param>
/// <param name="restoredNumber">Version restored by a rollback; null for other changes.</param>
public sealed class PlanVersion(
    Guid planId,
    int number,
    PlanVersionCause cause,
    string? authorId,
    DateTimeOffset createdAt,
    int? restoredNumber = null
)
{
    #region Static
    /// <summary>Creates a version with the current assignments of the plan.</summary>
    /// <param name="plan">Plan whose assignments are saved.</param>
    /// <param name="cause">What led to the change.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <param name="createdAt">Moment of the change, UTC.</param>
    /// <param name="restoredNumber">Number of the version restored by a rollback; null for other changes.</param>
    /// <returns>The new version.</returns>
    internal static PlanVersion Of(NightPlan plan, PlanVersionCause cause, string? authorId, DateTimeOffset createdAt, int? restoredNumber = null)
    {
        PlanVersion version = new(plan.Id, plan.LastVersion, cause, authorId, createdAt, restoredNumber);
        version.assignments.AddRange(plan.CopyAssignments());
        return version;
    }
    #endregion

    #region Instance
    /// <summary>Assignments at the moment of the change.</summary>
    private readonly List<PlanVersionAssignment> assignments = [];

    /// <summary>Plan the version belongs to.</summary>
    public Guid PlanId { get; private set; } = planId;

    /// <summary>Sequential number within the plan, starting from one.</summary>
    public int Number { get; private set; } = number;

    /// <summary>What led to the change.</summary>
    public PlanVersionCause Cause { get; private set; } = cause;

    /// <summary>User who made the change; null when the system made it.</summary>
    public string? AuthorId { get; private set; } = authorId;

    /// <summary>Moment of the change.</summary>
    public DateTimeOffset CreatedAt { get; private set; } = Guard.UtcMinute(createdAt, nameof(createdAt));

    /// <summary>Version restored by a rollback; null for other changes.</summary>
    public int? RestoredNumber { get; private set; } = restoredNumber;

    /// <summary>Assignments at the moment of the change.</summary>
    public IReadOnlyList<PlanVersionAssignment> Assignments
    {
        get => this.assignments;
    }

    /// <summary>Returns what to change in the current assignments to restore this version, leaving the fixed blocks in place.</summary>
    /// <param name="current">Current assignments of the plan.</param>
    /// <param name="fixedBlockIds">Blocks that have to stay in place.</param>
    /// <returns>The assignments to add, remove and move.</returns>
    public PlanDiff RestoreOver(IReadOnlyList<PlanVersionAssignment> current, IReadOnlySet<int> fixedBlockIds)
    {
        //What has to change in the current plan. The fixed blocks keep their current place, wherever this version has them.
        IEnumerable<PlanVersionAssignment> kept = current.Where(a => fixedBlockIds.Contains(a.ObservationBlockId));
        IEnumerable<PlanVersionAssignment> restored = Assignments.Where(a => !fixedBlockIds.Contains(a.ObservationBlockId));
        return PlanDiff.Between(current, kept.Concat(restored).ToList());
    }
    #endregion
}