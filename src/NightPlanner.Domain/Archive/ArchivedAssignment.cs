using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Archive;

/// <summary>Past observation imported into the archive: which block was observed, on what equipment and when.</summary>
/// <param name="observationBlockId">Observed block; the archive holds each block at most once.</param>
/// <param name="telescopeId">Telescope that made the observation.</param>
/// <param name="instrumentId">Instrument that made the observation.</param>
/// <param name="start">Start of the observation, UTC.</param>
/// <param name="end">End of the observation, UTC, exclusive.</param>
public sealed class ArchivedAssignment(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
{
    /// <summary>Observed block; the archive holds each block at most once.</summary>
    public int ObservationBlockId { get; private set; } = observationBlockId;

    /// <summary>Telescope that made the observation.</summary>
    public int TelescopeId { get; private set; } = telescopeId;

    /// <summary>Instrument that made the observation.</summary>
    public int InstrumentId { get; private set; } = instrumentId;

    /// <summary>Start of the observation, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));

    /// <summary>End of the observation, UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);
}