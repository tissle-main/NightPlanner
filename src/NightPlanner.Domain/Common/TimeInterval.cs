namespace NightPlanner.Domain.Common;

/// <summary>Half-open UTC interval <c>[Start, End)</c> with minute precision.</summary>
/// <remarks>Intervals that only touch do not overlap.</remarks>
public sealed record TimeInterval
{
    #region Static
    /// <summary>Returns the error code that creating an interval with these bounds would give, or null when they are valid.</summary>
    /// <param name="start">Start of the interval, UTC.</param>
    /// <param name="end">End of the interval, UTC, exclusive.</param>
    /// <returns>Code of the first error, or null when the bounds are valid.</returns>
    public static string? FindError(DateTimeOffset start, DateTimeOffset end)
    {
        return Guard.FindIntervalError(start, end);
    }
    #endregion

    #region Instance
    /// <summary>First moment of the interval.</summary>
    public DateTimeOffset Start { get; }

    /// <summary>Moment right after the interval.</summary>
    public DateTimeOffset End { get; }

    /// <summary>Length of the interval in minutes.</summary>
    public int DurationMinutes
    {
        get => (int)(End - Start).TotalMinutes;
    }

    /// <summary>Creates an interval and checks its bounds.</summary>
    /// <param name="start">First moment of the interval.</param>
    /// <param name="end">Moment right after the interval.</param>
    /// <exception cref="DomainException">A bound is not a whole UTC minute, or the end is not after the start.</exception>
    public TimeInterval(DateTimeOffset start, DateTimeOffset end)
    {
        Start = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
    }

    /// <summary>Tells whether the intervals have common time.</summary>
    /// <param name="other">Interval to compare with.</param>
    /// <returns><c>true</c> if the intervals have common time; otherwise, <c>false</c>.</returns>
    public bool Overlaps(TimeInterval other)
    {
        return Start < other.End && other.Start < End;
    }

    /// <summary>Tells whether the other interval lies entirely within this one.</summary>
    /// <param name="other">Interval to compare with.</param>
    /// <returns><c>true</c> if the other interval lies entirely within this one; otherwise, <c>false</c>.</returns>
    public bool Contains(TimeInterval other)
    {
        return Start <= other.Start && other.End <= End;
    }
    #endregion
}