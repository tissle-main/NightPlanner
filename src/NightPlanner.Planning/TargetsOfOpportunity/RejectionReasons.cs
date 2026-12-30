namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Reasons to reject a telescope that only concern targets of opportunity.</summary>
public static class RejectionReasons
{
    /// <summary>No installed instrument has the required capabilities.</summary>
    public const string InstrumentUnavailable = "INSTRUMENT_UNAVAILABLE";

    /// <summary>The night has no published plan.</summary>
    public const string NoPublishedPlan = "NO_PUBLISHED_PLAN";
}