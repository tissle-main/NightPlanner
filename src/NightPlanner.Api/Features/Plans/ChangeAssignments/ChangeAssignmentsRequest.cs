namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

/// <summary>Changes to make in a plan together.</summary>
/// <param name="Add">Blocks to add.</param>
/// <param name="Move">Blocks to move.</param>
/// <param name="Remove">Identifiers of the blocks to remove.</param>
internal sealed record ChangeAssignmentsRequest(
    IReadOnlyList<AddedAssignment>? Add,
    IReadOnlyList<MovedAssignment>? Move,
    IReadOnlyList<int>? Remove
)
{
    #region Static
    /// <summary>Largest number of changes in a request.</summary>
    public const int MaxChanges = 500;
    #endregion
}