using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.ObservationBlocks;

public sealed class Dependency(int predecessorId, int lagMinutes)
{
    public int PredecessorId { get; private set; } = predecessorId;
    public int LagMinutes { get; private set; } = Guard.AtLeast(lagMinutes, 0, ErrorCodes.DependencyLagInvalid, "Lag minutes");
}