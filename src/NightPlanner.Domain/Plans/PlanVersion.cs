using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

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
    internal static PlanVersion Of(NightPlan plan, PlanVersionCause cause, string? authorId, DateTimeOffset createdAt, int? restoredNumber = null)
    {
        PlanVersion version = new(plan.Id, plan.LastVersion, cause, authorId, createdAt, restoredNumber);
        version.assignments.AddRange(plan.CopyAssignments());
        return version;
    }
    #endregion

    #region Instance
    private readonly List<PlanVersionAssignment> assignments = [];

    public Guid PlanId { get; private set; } = planId;
    public int Number { get; private set; } = number;
    public PlanVersionCause Cause { get; private set; } = cause;
    public string? AuthorId { get; private set; } = authorId;
    public DateTimeOffset CreatedAt { get; private set; } = Guard.UtcMinute(createdAt, nameof(createdAt));
    public int? RestoredNumber { get; private set; } = restoredNumber;
    public IReadOnlyList<PlanVersionAssignment> Assignments
    {
        get => this.assignments;
    }

    public PlanDiff RestoreOver(IReadOnlyList<PlanVersionAssignment> current, IReadOnlySet<int> fixedBlockIds)
    {
        //What has to change in the current plan. The fixed blocks keep their current place, wherever this version has them.
        IEnumerable<PlanVersionAssignment> kept = current.Where(a => fixedBlockIds.Contains(a.ObservationBlockId));
        IEnumerable<PlanVersionAssignment> restored = Assignments.Where(a => !fixedBlockIds.Contains(a.ObservationBlockId));
        return PlanDiff.Between(current, kept.Concat(restored).ToList());
    }
    #endregion
}