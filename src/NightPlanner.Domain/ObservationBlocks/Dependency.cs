using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Requires a block to start no earlier than the given lag after its predecessor ends.</summary>
/// <param name="predecessorId">Block that has to be observed first.</param>
/// <param name="lagMinutes">Minimum time between the end of the predecessor and the start of the block, in minutes.</param>
public sealed class Dependency(int predecessorId, int lagMinutes)
{
    /// <summary>Block that has to be observed first.</summary>
    public int PredecessorId { get; private set; } = predecessorId;

    /// <summary>Minimum time between the end of the predecessor and the start of the block, in minutes.</summary>
    public int LagMinutes { get; private set; } = Guard.AtLeast(lagMinutes, 0, ErrorCodes.DependencyLagInvalid, "Lag minutes");
}