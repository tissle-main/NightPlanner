namespace NightPlanner.Planning.Rules;

public static class UnscheduledReasons
{
    public const int MaxLength = 32;
    public const string NotVisible = "NOT_VISIBLE";
    public const string TimeConstraint = "TIME_CONSTRAINT";
    public const string Weather = "WEATHER";
    public const string Moon = "MOON";
    public const string Maintenance = "MAINTENANCE";
    public const string DependencyUnmet = "DEPENDENCY_UNMET";
    public const string QuotaExceeded = "QUOTA_EXCEEDED";
    public const string NoFreeTime = "NO_FREE_TIME";
}