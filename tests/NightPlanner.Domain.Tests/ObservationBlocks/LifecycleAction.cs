namespace NightPlanner.Domain.Tests.ObservationBlocks;

public enum LifecycleAction
{
    Schedule,
    ReturnToPending,
    Start,
    Complete,
    Fail,
    Withdraw,
    Cancel,
}