namespace NightPlanner.Domain.Common;

/// <summary>Half-open UTC interval [Start, End) with minute precision.</summary>
/// <remarks>Intervals that only touch do not overlap: 22:00–23:00 and 23:00–23:30 are disjoint.</remarks>
public sealed record TimeInterval
{
    public DateTimeOffset Start { get; }
    public DateTimeOffset End { get; }
    public int DurationMinutes
    {
        get => (int)(End - Start).TotalMinutes;
    }

    public TimeInterval(DateTimeOffset start, DateTimeOffset end)
    {
        Start = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
    }

    public bool Overlaps(TimeInterval other)
    {
        return Start < other.End && other.Start < End;
    }
    public bool Contains(TimeInterval other)
    {
        return Start <= other.Start && other.End <= End;
    }
}