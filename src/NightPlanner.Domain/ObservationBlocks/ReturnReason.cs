namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Why a scheduled block left its plan.</summary>
public enum ReturnReason
{
    /// <summary>Displaced by a target of opportunity.</summary>
    Preempted,

    /// <summary>The forecast became unsuitable.</summary>
    Weather,

    /// <summary>The telescope is under maintenance.</summary>
    Maintenance,

    /// <summary>Removed from the plan by hand.</summary>
    Removed,

    /// <summary>The observation failed.</summary>
    Failed,

    /// <summary>The plan was rolled back to a version without the block.</summary>
    RolledBack,

    /// <summary>All the nights of the series instance have passed.</summary>
    Expired,
}