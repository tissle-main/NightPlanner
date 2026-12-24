using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Domain.Series;

public sealed record SeriesExpiry(IReadOnlyList<ObservationBlock> Missed, IReadOnlyList<ObservationBlock> Cancelled, bool HasFailed);