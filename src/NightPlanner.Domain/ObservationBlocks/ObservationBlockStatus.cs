namespace NightPlanner.Domain.ObservationBlocks;

public enum ObservationBlockStatus
{
    Pending,
    Scheduled,
    InProgress,
    Completed,
    Withdrawn,
    Cancelled,
    Abandoned,
    Missed,
}