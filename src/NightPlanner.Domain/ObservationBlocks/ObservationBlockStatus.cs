namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Stage in the life cycle of an observation block.</summary>
public enum ObservationBlockStatus
{
    /// <summary>Waits to be planned.</summary>
    Pending,

    /// <summary>Has a place in a published plan.</summary>
    Scheduled,

    /// <summary>Is being observed.</summary>
    InProgress,

    /// <summary>Was observed successfully.</summary>
    Completed,

    /// <summary>Was withdrawn by its owner.</summary>
    Withdrawn,

    /// <summary>Was cancelled together with a predecessor or its series.</summary>
    Cancelled,

    /// <summary>Ran out of attempts.</summary>
    Abandoned,

    /// <summary>Was not observed on any of its nights.</summary>
    Missed,
}