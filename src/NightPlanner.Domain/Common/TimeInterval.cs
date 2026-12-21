namespace NightPlanner.Domain.Common;

//Half-open [Start, End): intervals that only touch do not overlap.
public sealed record TimeInterval(DateTimeOffset Start, DateTimeOffset End)
{
    public DateTimeOffset Start { get; } = Guard.UtcMinute(Start, nameof(Start));
    public DateTimeOffset End { get; } = Guard.IntervalEnd(Start, End);
    public int DurationMinutes
    {
        get => (int)(End - Start).TotalMinutes;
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