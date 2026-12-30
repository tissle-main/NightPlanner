using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

/// <summary>Time during which a telescope is under maintenance and cannot observe.</summary>
/// <param name="telescopeId">Telescope under maintenance.</param>
/// <param name="start">Start of the maintenance, UTC.</param>
/// <param name="end">End of the maintenance, UTC, exclusive.</param>
public sealed class MaintenanceWindow(int telescopeId, DateTimeOffset start, DateTimeOffset end)
{
    #region Static
    /// <summary>Longest window, in days.</summary>
    public const int MaxDays = 31;

    /// <summary>Requires an end after the start that keeps the window within the allowed length.</summary>
    /// <param name="start">Start of the interval, UTC.</param>
    /// <param name="end">End of the interval, UTC, exclusive.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The end is not a whole UTC minute, is not after the start or makes the window too long.</exception>
    private static DateTimeOffset RequireEnd(DateTimeOffset start, DateTimeOffset end)
    {
        Guard.IntervalEnd(start, end);
        if(end - start > TimeSpan.FromDays(MaxDays))
        {
            throw new DomainException(
                code: ErrorCodes.MaintenanceTooLong,
                message: FormattableString.Invariant($"A maintenance window must not be longer than {MaxDays} days.")
            );
        }
        return end;
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Telescope under maintenance.</summary>
    public int TelescopeId { get; private set; } = telescopeId;

    /// <summary>Start of the maintenance, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));

    /// <summary>End of the maintenance, UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; } = RequireEnd(start, end);

    /// <summary>Time of the maintenance as an interval.</summary>
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    /// <summary>Tells whether an observation started at the given moment gets into the window.</summary>
    /// <param name="assignment">Planned time of the observation.</param>
    /// <param name="startedAt">Start of the observation, UTC.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <returns><c>true</c> if an observation started at the given moment gets into the window; otherwise, <c>false</c>.</returns>
    private bool Affects(TimeInterval assignment, DateTimeOffset startedAt, DateTimeOffset now)
    {
        //An observation can start and end later than planned, so the time it really takes counts as well as the planned one.
        DateTimeOffset expectedEnd = startedAt.AddMinutes(assignment.DurationMinutes);
        return assignment.Overlaps(Interval) || (startedAt < End && (expectedEnd > Start || now >= Start));
    }

    /// <summary>Throws when the window has already ended.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The window has already ended.</exception>
    public void RequireNotEnded(DateTimeOffset now)
    {
        if(End <= now)
        {
            throw new DomainException(ErrorCodes.MaintenanceInPast, "The maintenance window has already ended.");
        }
    }

    /// <summary>Throws when the telescope is making an observation that gets into the window.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="assignment">Planned time of the observation.</param>
    /// <param name="startedAt">Actual start of the running observation, UTC.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The observation gets into the window.</exception>
    public void RequireNoRunning(int observationBlockId, TimeInterval assignment, DateTimeOffset startedAt, DateTimeOffset now)
    {
        if(Affects(assignment, startedAt, now))
        {
            throw new DomainException(
                code: ErrorCodes.MaintenanceObservationRunning,
                message: $"Telescope {TelescopeId} is observing block {observationBlockId} during the maintenance window.",
                kind: DomainErrorKind.Conflict
            );
        }
    }

    /// <summary>Throws when an observation started now would get into the window.</summary>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="assignment">Planned time of the observation.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The observation would get into the window.</exception>
    public void RequireStartAllowed(int observationBlockId, TimeInterval assignment, DateTimeOffset now)
    {
        if(Affects(assignment, startedAt: now, now))
        {
            throw new DomainException(
                code: ErrorCodes.TelescopeInMaintenance,
                message: $"Observation block {observationBlockId} cannot start: telescope {TelescopeId} is under maintenance.",
                kind: DomainErrorKind.Conflict
            );
        }
    }
    #endregion
}