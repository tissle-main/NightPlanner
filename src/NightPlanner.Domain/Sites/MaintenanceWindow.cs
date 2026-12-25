using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

public sealed class MaintenanceWindow(int telescopeId, DateTimeOffset start, DateTimeOffset end)
{
    #region Static
    public const int MaxDays = 31;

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
    public int Id { get; internal init; }
    public int TelescopeId { get; private set; } = telescopeId;
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));
    public DateTimeOffset End { get; private set; } = RequireEnd(start, end);
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    private bool Affects(TimeInterval assignment, DateTimeOffset startedAt, DateTimeOffset now)
    {
        //An observation can start and end later than planned, so the time it really takes counts as well as the planned one.
        DateTimeOffset expectedEnd = startedAt.AddMinutes(assignment.DurationMinutes);
        return assignment.Overlaps(Interval) || (startedAt < End && (expectedEnd > Start || now >= Start));
    }
    public void RequireNotEnded(DateTimeOffset now)
    {
        if(End <= now)
        {
            throw new DomainException(ErrorCodes.MaintenanceInPast, "The maintenance window has already ended.");
        }
    }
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