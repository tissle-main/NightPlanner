using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

internal sealed record PlanDiffResponse(
    IReadOnlyList<VersionAssignmentResponse> Added,
    IReadOnlyList<VersionAssignmentResponse> Removed,
    IReadOnlyList<MovedAssignmentResponse> Moved,
    int Unchanged
)
{
    #region Static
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