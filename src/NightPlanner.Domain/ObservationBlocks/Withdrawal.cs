namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Result of withdrawing a block.</summary>
/// <param name="Cancelled">Dependent blocks cancelled together with it.</param>
/// <param name="ReleasedMinutes">Reserved minutes returned to the program.</param>
public sealed record Withdrawal(IReadOnlyList<ObservationBlock> Cancelled, int ReleasedMinutes);