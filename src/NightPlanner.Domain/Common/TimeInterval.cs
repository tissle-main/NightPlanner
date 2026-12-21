namespace NightPlanner.Domain.Common;

//Half-open [Start, End): intervals that only touch do not overlap.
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