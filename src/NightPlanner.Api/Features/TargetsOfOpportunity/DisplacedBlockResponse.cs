namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal sealed record DisplacedBlockResponse(
    int ObId,
    decimal Value,
    string Cause,
    TooPlaceResponse Previous,
    TooPlaceResponse? Replacement
)
{
    #region Static
    public const string OverlapCause = "overlap";
    public const string DependencyCause = "dependency";
    #endregion
}