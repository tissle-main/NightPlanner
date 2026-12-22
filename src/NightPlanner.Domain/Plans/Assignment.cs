using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Plans;

public sealed class Assignment(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
{
    public int Id { get; private set; }
    public int ObservationBlockId { get; private set; } = observationBlockId;
    public int TelescopeId { get; private set; } = telescopeId;
    public int InstrumentId { get; private set; } = instrumentId;
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    internal void MoveTo(int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        DateTimeOffset newStart = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
        Start = newStart;
        TelescopeId = telescopeId;
        InstrumentId = instrumentId;
    }
}