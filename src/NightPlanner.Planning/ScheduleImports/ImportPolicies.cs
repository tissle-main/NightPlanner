namespace NightPlanner.Planning.ScheduleImports;

public static class ImportPolicies
{
    public const string RejectAll = "reject-all";
    public const string SkipConflicting = "skip-conflicting";
    public const string MaximizeKept = "maximize-kept";

    public static IReadOnlyList<string> Names { get; } = [RejectAll, SkipConflicting, MaximizeKept];

    public static ImportPolicy? Find(string name)
    {
        return name switch
        {
            RejectAll => ImportPolicy.RejectAll,
            SkipConflicting => ImportPolicy.SkipConflicting,
            MaximizeKept => ImportPolicy.MaximizeKept,
            _ => null,
        };
    }
}