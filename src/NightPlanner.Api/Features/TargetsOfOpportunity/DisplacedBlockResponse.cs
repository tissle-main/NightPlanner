namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Block displaced by a target of opportunity.</summary>
/// <param name="ObId">Displaced observation block.</param>
/// <param name="Value">Value of the block.</param>
/// <param name="Cause">Why it was displaced.</param>
/// <param name="Previous">Place it had.</param>
/// <param name="Replacement">New place in the same plan; null when none was found.</param>
internal sealed record DisplacedBlockResponse(
    int ObId,
    decimal Value,
    string Cause,
    TooPlaceResponse Previous,
    TooPlaceResponse? Replacement
)
{
    #region Static
    /// <summary>The block was in the way.</summary>
    public const string OverlapCause = "overlap";

    /// <summary>The block depends on a displaced one.</summary>
    public const string DependencyCause = "dependency";
    #endregion
}