namespace NightPlanner.Domain.ObservationBlocks;

public sealed record Withdrawal(IReadOnlyList<ObservationBlock> Cancelled, int ReleasedMinutes);