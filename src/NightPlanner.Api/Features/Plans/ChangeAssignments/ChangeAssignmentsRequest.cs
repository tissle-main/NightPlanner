namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal sealed record ChangeAssignmentsRequest(
    IReadOnlyList<AddedAssignment>? Add,
    IReadOnlyList<MovedAssignment>? Move,
    IReadOnlyList<int>? Remove
)
{
    #region Static
    public const int MaxChanges = 500;
    #endregion
}