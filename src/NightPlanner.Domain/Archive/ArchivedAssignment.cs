using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Archive;

public sealed class ArchivedAssignment(int observationBlockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
{
    public int ObservationBlockId { get; private set; } = observationBlockId;
    public int TelescopeId { get; private set; } = telescopeId;
    public int InstrumentId { get; private set; } = instrumentId;
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);
}