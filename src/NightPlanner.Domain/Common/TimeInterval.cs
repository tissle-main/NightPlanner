namespace NightPlanner.Domain.Common;

public sealed record TimeInterval
{
    #region Static
    public static string? FindError(DateTimeOffset start, DateTimeOffset end)
    {
        return Guard.FindIntervalError(start, end);
    }
    #endregion

    #region Instance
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
    #endregion
}