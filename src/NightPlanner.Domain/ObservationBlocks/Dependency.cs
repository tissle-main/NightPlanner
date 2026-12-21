using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.ObservationBlocks;

//The dependent block may start no earlier than LagMinutes after the predecessor ends.
public sealed class Dependency(int predecessorId, int lagMinutes)
{
    public int PredecessorId { get; private set; } = predecessorId;
    public int LagMinutes { get; private set; } = Guard.AtLeast(lagMinutes, 0, "dependency_lag_invalid", "Lag minutes");
}