namespace NightPlanner.Domain.Plans;

/// <summary>What led to a new version of a plan.</summary>
public enum PlanVersionCause
{
    /// <summary>The plan was published.</summary>
    Publication,

    /// <summary>The assignments were changed by hand.</summary>
    ManualChange,

    /// <summary>A target of opportunity was inserted.</summary>
    Opportunity,

    /// <summary>The forecast changed.</summary>
    Weather,

    /// <summary>A maintenance window was added.</summary>
    Maintenance,

    /// <summary>A block was withdrawn.</summary>
    Withdrawal,

    /// <summary>An earlier version was restored.</summary>
    Rollback,

    /// <summary>An observation failed.</summary>
    Failure,

    /// <summary>Instances of a series were missed or cancelled.</summary>
    SeriesExpiry,
}