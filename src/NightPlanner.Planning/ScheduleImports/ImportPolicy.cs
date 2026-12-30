namespace NightPlanner.Planning.ScheduleImports;

/// <summary>What to do with an import that has conflicts.</summary>
public enum ImportPolicy
{
    /// <summary>Save nothing.</summary>
    RejectAll,

    /// <summary>Save only the records without any conflict.</summary>
    SkipConflicting,

    /// <summary>Resolve conflicts so that as many records as possible are saved.</summary>
    MaximizeKept,
}