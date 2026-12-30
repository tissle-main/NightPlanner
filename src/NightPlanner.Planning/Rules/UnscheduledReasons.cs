namespace NightPlanner.Planning.Rules;

/// <summary>Reasons why a block did not get into a plan.</summary>
/// <remarks>The values are stored and returned by the API.</remarks>
public static class UnscheduledReasons
{
    /// <summary>Longest reason, in characters.</summary>
    public const int MaxLength = 32;

    /// <summary>The target is not visible long enough.</summary>
    public const string NotVisible = "NOT_VISIBLE";

    /// <summary>The allowed time of the block does not fit.</summary>
    public const string TimeConstraint = "TIME_CONSTRAINT";

    /// <summary>The weather is not suitable.</summary>
    public const string Weather = "WEATHER";

    /// <summary>The Moon is too bright or too close.</summary>
    public const string Moon = "MOON";

    /// <summary>The telescope is under maintenance.</summary>
    public const string Maintenance = "MAINTENANCE";

    /// <summary>A predecessor is not ready.</summary>
    public const string DependencyUnmet = "DEPENDENCY_UNMET";

    /// <summary>The program does not have enough time left.</summary>
    public const string QuotaExceeded = "QUOTA_EXCEEDED";

    /// <summary>All suitable time is taken.</summary>
    public const string NoFreeTime = "NO_FREE_TIME";
}