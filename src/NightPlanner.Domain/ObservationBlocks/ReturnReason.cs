namespace NightPlanner.Domain.ObservationBlocks;

public enum ReturnReason
{
    Preempted,
    Weather,
    Maintenance,
    Removed,
    Failed,
    RolledBack,
    Expired,
}