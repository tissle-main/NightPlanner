using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Targets;

public sealed class VisibilityWindow(int targetId, int nightId, DateTimeOffset start, DateTimeOffset end)
{
    public long Id { get; private set; }
    public int TargetId { get; private set; } = targetId;
    public int NightId { get; private set; } = nightId;
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);
    public TimeInterval Interval
    {
        get => new(Start, End);
    }
}