using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

/// <summary>Place of an observation block in a plan: telescope, instrument and time.</summary>
/// <param name="observationBlockId">Assigned block.</param>
/// <param name="telescopeId">Telescope that makes the observation.</param>
/// <param name="instrumentId">Instrument that makes the observation.</param>
/// <param name="start">Planned start, UTC.</param>
/// <param name="end">Planned end, UTC, exclusive.</param>
public sealed class Assignment(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
{
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; private set; }

    /// <summary>Assigned block.</summary>
    public int ObservationBlockId { get; private set; } = observationBlockId;

    /// <summary>Telescope that makes the observation.</summary>
    public int TelescopeId { get; private set; } = telescopeId;

    /// <summary>Instrument that makes the observation.</summary>
    public int InstrumentId { get; private set; } = instrumentId;

    /// <summary>Planned start, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));

    /// <summary>Planned end, UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);

    /// <summary>Planned time as an interval.</summary>
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    /// <summary>Changes the telescope, instrument and time.</summary>
    /// <param name="telescopeId">New telescope.</param>
    /// <param name="instrumentId">New instrument.</param>
    /// <param name="start">New start, UTC.</param>
    /// <param name="end">New end, UTC, exclusive.</param>
    /// <exception cref="DomainException">A bound is not a whole UTC minute, or the end is not after the start.</exception>
    /// <remarks>Invalid times change nothing.</remarks>
    internal void MoveTo(int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        DateTimeOffset newStart = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
        Start = newStart;
        TelescopeId = telescopeId;
        InstrumentId = instrumentId;
    }
}