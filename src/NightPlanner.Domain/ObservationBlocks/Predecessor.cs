namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Predecessor to be added to a block, with the lag after it.</summary>
/// <param name="Block">Block that has to be observed first.</param>
/// <param name="LagMinutes">Minimum time after the end of the predecessor, in minutes.</param>
public sealed record Predecessor(ObservationBlock Block, int LagMinutes);