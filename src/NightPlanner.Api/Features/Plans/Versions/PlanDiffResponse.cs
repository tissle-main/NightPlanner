using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Difference between two versions of a plan.</summary>
/// <param name="Added">Assignments that are only in the second version.</param>
/// <param name="Removed">Assignments that are only in the first version.</param>
/// <param name="Moved">Blocks with another place or time.</param>
/// <param name="Unchanged">Number of blocks that are the same.</param>
internal sealed record PlanDiffResponse(
    IReadOnlyList<VersionAssignmentResponse> Added,
    IReadOnlyList<VersionAssignmentResponse> Removed,
    IReadOnlyList<MovedAssignmentResponse> Moved,
    int Unchanged
)
{
    #region Static
    /// <summary>Compares two versions; a missing first one counts as empty.</summary>
    /// <param name="from">Earlier version; null when there is none.</param>
    /// <param name="to">Later version.</param>
    /// <returns>The difference between the versions.</returns>
    public static PlanDiffResponse Between(PlanVersion? from, PlanVersion to)
    {
        PlanDiff diff = PlanDiff.Between(from?.Assignments ?? [], to.Assignments);
        return new PlanDiffResponse(
            Added: diff.Added.Select(VersionAssignmentResponse.From).ToList(),
            Removed: diff.Removed.Select(VersionAssignmentResponse.From).ToList(),
            Moved: diff.Moved.Select(
                m => new MovedAssignmentResponse(
                    ObId: m.To.ObservationBlockId,
                    From: VersionAssignmentResponse.From(m.From),
                    To: VersionAssignmentResponse.From(m.To)
                )
            ).ToList(),
            Unchanged: diff.Unchanged
        );
    }
    #endregion
}