namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Names of the import policies in the API.</summary>
public static class ImportPolicies
{
    /// <summary>Name of the policy that rejects a file with conflicts.</summary>
    public const string RejectAll = "reject-all";

    /// <summary>Name of the policy that skips all conflicting records.</summary>
    public const string SkipConflicting = "skip-conflicting";

    /// <summary>Name of the policy that keeps as many records as possible.</summary>
    public const string MaximizeKept = "maximize-kept";

    /// <summary>All the names.</summary>
    public static IReadOnlyList<string> Names { get; } = [RejectAll, SkipConflicting, MaximizeKept];

    /// <summary>Returns the policy with this name, or null when it is unknown.</summary>
    /// <param name="name">Name of the policy.</param>
    /// <returns>The policy with this name, or null when it is unknown.</returns>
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