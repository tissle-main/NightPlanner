namespace NightPlanner.Domain.ObservationBlocks;

public sealed record Predecessor(ObservationBlock Block, int LagMinutes);