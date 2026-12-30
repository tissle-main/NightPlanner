using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Domain.Series;

/// <summary>Result of checking a series for overdue instances.</summary>
/// <param name="Missed">Instances marked as missed.</param>
/// <param name="Cancelled">Instances cancelled because the series has failed.</param>
/// <param name="HasFailed">Whether the series failed during this check.</param>
public sealed record SeriesExpiry(IReadOnlyList<ObservationBlock> Missed, IReadOnlyList<ObservationBlock> Cancelled, bool HasFailed);