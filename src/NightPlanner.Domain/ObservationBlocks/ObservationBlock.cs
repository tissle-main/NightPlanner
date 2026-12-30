using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Smallest unit of planning: one uninterrupted observation of one target.</summary>
/// <param name="programId">Program that owns the block; null for a target of opportunity.</param>
/// <param name="targetId">Target to observe.</param>
/// <param name="durationMinutes">Duration of the observation, in minutes.</param>
/// <param name="requiredCapabilities">Capabilities that a single instrument must have.</param>
/// <param name="maxCloudCover">Highest acceptable cloud cover, in percent.</param>
/// <param name="maxSeeing">Highest acceptable seeing, in arcseconds.</param>
/// <param name="earliestStart">Earliest allowed start; null when the start is not limited.</param>
/// <param name="latestStart">Latest allowed start; null when the start is not limited.</param>
/// <param name="submittedAt">Moment when the block was submitted; longer waiting raises its priority.</param>
/// <param name="maxMoonIllumination">Highest acceptable illumination of the Moon while it is up, in percent; null when there is no limit.</param>
/// <param name="minMoonDistanceDeg">Smallest acceptable distance to the Moon while it is up, in degrees; null when there is no limit.</param>
/// <remarks>The status changes only through the methods of the block, which also keep the quota of its program up to date.</remarks>
public sealed class ObservationBlock(
    int? programId,
    int targetId,
    int durationMinutes,
    IReadOnlyList<string> requiredCapabilities,
    decimal maxCloudCover,
    decimal maxSeeing,
    DateTimeOffset? earliestStart,
    DateTimeOffset? latestStart,
    DateTimeOffset submittedAt,
    decimal? maxMoonIllumination = null,
    double? minMoonDistanceDeg = null
)
{
    #region Static
    /// <summary>Shortest observation, in minutes.</summary>
    public const int MinDurationMinutes = 5;

    /// <summary>Longest observation, in minutes.</summary>
    public const int MaxDurationMinutes = 480;

    /// <summary>Number of failed attempts after which a block is abandoned.</summary>
    public const int MaxFailedAttempts = 3;

    /// <summary>Largest possible angular distance to the Moon, in degrees.</summary>
    public const double MaxMoonDistanceDeg = 180d;

    /// <summary>Statuses in which the observation has not begun and can still be called off.</summary>
    private static readonly ObservationBlockStatus[] NotStarted = [ObservationBlockStatus.Pending, ObservationBlockStatus.Scheduled];

    /// <summary>Requires an execution window for a block without a program.</summary>
    /// <param name="programId">Program of the block; null for a target of opportunity.</param>
    /// <param name="earliestStart">Earliest allowed start; null when it is not limited.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The block has neither a program nor an execution window.</exception>
    private static int? RequireOwner(int? programId, DateTimeOffset? earliestStart)
    {
        if(IsMissingWindow(programId, earliestStart))
        {
            throw new DomainException(ErrorCodes.ObStartWindowIncomplete, "A target of opportunity must have an execution window.");
        }
        return programId;

        static bool IsMissingWindow(int? programId, DateTimeOffset? earliestStart)
        {
            return programId is null && earliestStart is null;
        }
    }

    /// <summary>Requires both bounds of the start window or none, and returns the earliest start.</summary>
    /// <param name="earliestStart">Earliest allowed start; null when it is not limited.</param>
    /// <param name="latestStart">Latest allowed start; null when it is not limited.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">Only one bound is set, or the start is not a whole UTC minute.</exception>
    private static DateTimeOffset? RequireEarliestStart(DateTimeOffset? earliestStart, DateTimeOffset? latestStart)
    {
        if(earliestStart.HasValue != latestStart.HasValue)
        {
            throw new DomainException(ErrorCodes.ObStartWindowIncomplete, "Earliest and latest start must be set together.");
        }
        if(earliestStart is null)
        {
            return null;
        }
        return Guard.UtcMinute(earliestStart.Value, nameof(earliestStart));
    }

    /// <summary>Requires a latest start that is not before the earliest one.</summary>
    /// <param name="earliestStart">Earliest allowed start; null when it is not limited.</param>
    /// <param name="latestStart">Latest allowed start; null when it is not limited.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The latest start is before the earliest one or is not a whole UTC minute.</exception>
    private static DateTimeOffset? RequireLatestStart(DateTimeOffset? earliestStart, DateTimeOffset? latestStart)
    {
        if(latestStart is null)
        {
            return null;
        }
        Guard.UtcMinute(latestStart.Value, nameof(latestStart));
        if(latestStart < earliestStart)
        {
            throw new DomainException(ErrorCodes.ObStartWindowInvalid, "Earliest start must not be after latest start.");
        }
        return latestStart;
    }

    /// <summary>Requires a percentage when the limit is set.</summary>
    /// <param name="value">Limit to check; null when there is none.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The limit is not a percentage.</exception>
    private static decimal? RequireMoonIllumination(decimal? value)
    {
        if(value is not decimal illumination)
        {
            return null;
        }
        return Guard.InRange(illumination, Limits.PercentMin, Limits.PercentMax, ErrorCodes.ObMaxMoonIlluminationInvalid, "Max Moon illumination");
    }

    /// <summary>Requires a possible angular distance when the limit is set.</summary>
    /// <param name="value">Limit to check; null when there is none.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The limit is not a possible angular distance.</exception>
    private static double? RequireMoonDistance(double? value)
    {
        if(value is not double distance)
        {
            return null;
        }
        return Guard.InRange(distance, 0d, MaxMoonDistanceDeg, ErrorCodes.ObMinMoonDistanceInvalid, "Min Moon distance");
    }

    /// <summary>Creates an urgent block without a program that has to be observed completely between the window start and the deadline.</summary>
    /// <param name="targetId">Identifier of the target.</param>
    /// <param name="durationMinutes">Duration of the observation, in minutes.</param>
    /// <param name="requiredCapabilities">Capabilities that a single instrument must have.</param>
    /// <param name="maxCloudCover">Highest acceptable cloud cover, in percent.</param>
    /// <param name="maxSeeing">Highest acceptable seeing, in arcseconds.</param>
    /// <param name="windowStart">Earliest start of the observation, UTC.</param>
    /// <param name="deadline">Moment by which the observation has to end, UTC.</param>
    /// <param name="submittedAt">Moment of submission.</param>
    /// <param name="maxMoonIllumination">Highest acceptable illumination of the Moon, in percent; null when there is no limit.</param>
    /// <param name="minMoonDistanceDeg">Smallest acceptable distance to the Moon, in degrees; null when there is no limit.</param>
    /// <returns>The new block.</returns>
    /// <exception cref="DomainException">A value is not valid, or the window is shorter than the duration.</exception>
    public static ObservationBlock CreateTargetOfOpportunity(
        int targetId,
        int durationMinutes,
        IReadOnlyList<string> requiredCapabilities,
        decimal maxCloudCover,
        decimal maxSeeing,
        DateTimeOffset windowStart,
        DateTimeOffset deadline,
        DateTimeOffset submittedAt,
        decimal? maxMoonIllumination = null,
        double? minMoonDistanceDeg = null
    )
    {
        Guard.InRange(durationMinutes, MinDurationMinutes, MaxDurationMinutes, ErrorCodes.ObDurationInvalid, "Duration minutes");
        Guard.UtcMinute(windowStart, nameof(windowStart));
        Guard.UtcMinute(deadline, nameof(deadline));
        if(IsTooShort(windowStart, deadline, durationMinutes))
        {
            throw new DomainException(ErrorCodes.TooWindowTooShort, "The window from its start to the deadline is shorter than the duration.");
        }

        //The block fits into the window exactly when it starts in this range.
        return new ObservationBlock(
            programId: null,
            targetId: targetId,
            durationMinutes: durationMinutes,
            requiredCapabilities: requiredCapabilities,
            maxCloudCover: maxCloudCover,
            maxSeeing: maxSeeing,
            earliestStart: windowStart,
            latestStart: deadline.AddMinutes(-durationMinutes),
            submittedAt: submittedAt,
            maxMoonIllumination: maxMoonIllumination,
            minMoonDistanceDeg: minMoonDistanceDeg
        );

        static bool IsTooShort(DateTimeOffset windowStart, DateTimeOffset deadline, int durationMinutes)
        {
            return (deadline - windowStart).TotalMinutes < durationMinutes;
        }
    }
    #endregion

    #region Instance
    /// <summary>Predecessors of the block with their lags.</summary>
    private readonly List<Dependency> dependencies = [];

    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Program that owns the block; null for a target of opportunity.</summary>
    public int? ProgramId { get; private set; } = RequireOwner(programId, earliestStart);

    /// <summary>Target to observe.</summary>
    public int TargetId { get; private set; } = targetId;

    /// <summary>Duration of the observation, in minutes.</summary>
    public int DurationMinutes { get; private set; } = Guard.InRange(
        value: durationMinutes,
        min: MinDurationMinutes,
        max: MaxDurationMinutes,
        code: ErrorCodes.ObDurationInvalid,
        name: "Duration minutes"
    );

    /// <summary>Capabilities that a single instrument must have.</summary>
    public IReadOnlyList<string> RequiredCapabilities { get; private set; } = Capabilities.Normalize(
        capabilities: requiredCapabilities,
        code: ErrorCodes.ObCapabilityInvalid
    );

    /// <summary>Highest acceptable cloud cover, in percent.</summary>
    public decimal MaxCloudCover { get; private set; } = Guard.InRange(
        value: maxCloudCover,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ObMaxCloudCoverInvalid,
        name: "Max cloud cover"
    );

    /// <summary>Highest acceptable seeing, in arcseconds.</summary>
    public decimal MaxSeeing { get; private set; } = Guard.Positive(maxSeeing, ErrorCodes.ObMaxSeeingInvalid, "Max seeing");

    /// <summary>Highest acceptable illumination of the Moon while it is up, in percent; null when there is no limit.</summary>
    public decimal? MaxMoonIllumination { get; private set; } = RequireMoonIllumination(maxMoonIllumination);

    /// <summary>Smallest acceptable distance to the Moon while it is up, in degrees; null when there is no limit.</summary>
    public double? MinMoonDistanceDeg { get; private set; } = RequireMoonDistance(minMoonDistanceDeg);

    /// <summary>Earliest allowed start; null when the start is not limited.</summary>
    public DateTimeOffset? EarliestStart { get; private set; } = RequireEarliestStart(earliestStart, latestStart);

    /// <summary>Latest allowed start; null when the start is not limited.</summary>
    public DateTimeOffset? LatestStart { get; private set; } = RequireLatestStart(earliestStart, latestStart);

    /// <summary>Moment when the block was submitted; longer waiting raises its priority.</summary>
    public DateTimeOffset SubmittedAt { get; private set; } = Guard.UtcMinute(submittedAt, nameof(submittedAt));

    /// <summary>Current stage of the life cycle.</summary>
    public ObservationBlockStatus Status { get; private set; } = ObservationBlockStatus.Pending;

    /// <summary>Number of attempts that failed.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>Why the block last left a plan; null if it never did.</summary>
    public ReturnReason? LastReturnReason { get; private set; }

    /// <summary>Actual start of the observation.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>Actual end of the observation.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Series the block is an instance of; null for a separate block.</summary>
    public int? SeriesId { get; private set; }

    /// <summary>Zero-based position of the instance in its series.</summary>
    public int? SeriesIndex { get; private set; }

    /// <summary>First night on which the instance can be observed.</summary>
    public DateOnly? FirstNight { get; private set; }

    /// <summary>Last night on which the instance can be observed.</summary>
    public DateOnly? LastNight { get; private set; }

    /// <summary>Whether the block can only be observed at a certain time or on certain nights.</summary>
    public bool IsTimeCritical
    {
        get => EarliestStart is not null || SeriesId is not null;
    }

    /// <summary>Whether the block is an urgent observation without a program.</summary>
    public bool IsTargetOfOpportunity
    {
        get => ProgramId is null;
    }

    /// <summary>Whether the observation has not begun and can still be called off.</summary>
    public bool IsNotStarted
    {
        get => NotStarted.Contains(Status);
    }

    /// <summary>Whether the observation has begun or is completed.</summary>
    public bool IsExecuted
    {
        get => Status is ObservationBlockStatus.InProgress or ObservationBlockStatus.Completed;
    }

    /// <summary>Predecessors of the block with their lags.</summary>
    public IReadOnlyList<Dependency> Dependencies
    {
        get => this.dependencies;
    }

    /// <summary>Throws unless the block is in one of the allowed statuses.</summary>
    /// <param name="action">Name of the action for the error message.</param>
    /// <param name="allowed">Statuses in which the action is possible.</param>
    /// <exception cref="DomainException">The block is in another status.</exception>
    private void RequireStatus(string action, params ReadOnlySpan<ObservationBlockStatus> allowed)
    {
        if(!allowed.Contains(Status))
        {
            throw new DomainException(
                code: ErrorCodes.ObInvalidTransition,
                message: $"Cannot {action} observation block {Id} in status {Status}.",
                kind: DomainErrorKind.Conflict
            );
        }
    }

    /// <summary>Throws when the given program is not the owner of the block.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The block belongs to another program.</exception>
    private void RequireProgram(ScienceProgram? program)
    {
        //Only a target of opportunity has no program, so no other block can change its status without the quota.
        if(program?.Id != ProgramId)
        {
            throw new DomainException(
                code: ErrorCodes.ObProgramMismatch,
                message: $"Observation block {Id} belongs to {Describe(ProgramId)}, not to {Describe(program?.Id)}."
            );
        }

        static string Describe(int? programId)
        {
            return programId is null ? "no program" : $"program {programId}";
        }
    }

    /// <summary>Throws for a target of opportunity, which keeps its place in the plan.</summary>
    /// <exception cref="DomainException">The block is a target of opportunity.</exception>
    private void RequireReplaceable()
    {
        if(IsTargetOfOpportunity)
        {
            throw new DomainException(
                code: ErrorCodes.TooFixed,
                message: $"Observation block {Id} is a target of opportunity and keeps its place in the plan.",
                kind: DomainErrorKind.Conflict
            );
        }
    }

    /// <summary>Throws when the block cannot depend on the given predecessor.</summary>
    /// <param name="predecessor">Block to depend on.</param>
    /// <exception cref="DomainException">The predecessor is the block itself, is in another program or will never be completed.</exception>
    /// <exception cref="InvalidOperationException">The predecessor has no identifier yet.</exception>
    private void RequireEligible(ObservationBlock predecessor)
    {
        if(IsSelf())
        {
            throw new DomainException(ErrorCodes.DependencySelf, $"Observation block {Id} cannot depend on itself.");
        }
        if(IsOutsideProgram())
        {
            throw new DomainException(ErrorCodes.DependencyOtherProgram, $"Predecessor {predecessor.Id} belongs to another program.");
        }
        if(IsUnavailable(predecessor.Status))
        {
            throw new DomainException(
                code: ErrorCodes.DependencyPredecessorUnavailable,
                message: $"Predecessor {predecessor.Id} is {predecessor.Status} and will never be completed."
            );
        }
        if(predecessor.Id == 0)
        {
            throw new InvalidOperationException("A predecessor must have an identifier before it can be referenced.");
        }

        bool IsSelf()
        {
            return ReferenceEquals(predecessor, this) || (Id != 0 && predecessor.Id == Id);
        }

        bool IsOutsideProgram()
        {
            return IsTargetOfOpportunity || predecessor.ProgramId != ProgramId;
        }

        static bool IsUnavailable(ObservationBlockStatus status)
        {
            return status is ObservationBlockStatus.Withdrawn
                or ObservationBlockStatus.Cancelled
                or ObservationBlockStatus.Abandoned
                or ObservationBlockStatus.Missed;
        }
    }

    /// <summary>Returns the reserved minutes to the program when the block is scheduled.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The program has fewer reserved minutes than the block needs.</exception>
    private void ReleaseIfScheduled(ScienceProgram? program)
    {
        if(Status == ObservationBlockStatus.Scheduled)
        {
            program?.Release(DurationMinutes);
        }
    }

    /// <summary>Makes the block an instance of a series.</summary>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <param name="index">Zero-based position of the instance in the series.</param>
    /// <param name="nights">Nights on which the instance can be observed.</param>
    internal void JoinSeries(int seriesId, int index, NightRange nights)
    {
        SeriesId = seriesId;
        SeriesIndex = index;
        FirstNight = nights.First;
        LastNight = nights.Last;
    }

    /// <summary>Throws when none of the instruments has all the required capabilities.</summary>
    /// <param name="instruments">Instruments among which a suitable one is looked for.</param>
    /// <exception cref="DomainException">No instrument has all the required capabilities.</exception>
    public void RequireCoveredBy(IEnumerable<Instrument> instruments)
    {
        if(!instruments.Any(IsCovering))
        {
            throw new DomainException(
                code: ErrorCodes.ObNoCapableInstrument,
                message: $"No instrument covers the requirements: {string.Join(", ", RequiredCapabilities)}."
            );
        }

        bool IsCovering(Instrument instrument)
        {
            return instrument.Covers(RequiredCapabilities);
        }
    }

    /// <summary>Replaces all the dependencies of a pending block.</summary>
    /// <param name="predecessors">All the new predecessors with their lags.</param>
    /// <exception cref="DomainException">The block is not pending, or a predecessor is repeated or not suitable.</exception>
    /// <exception cref="InvalidOperationException">A predecessor has no identifier yet.</exception>
    /// <remarks>Cycles through other blocks are not detected here: that needs the whole graph.</remarks>
    public void ReplaceDependencies(IEnumerable<Predecessor> predecessors)
    {
        RequireStatus("change dependencies of", ObservationBlockStatus.Pending);
        List<Dependency> replacement = [];
        HashSet<int> predecessorIds = [];
        foreach(Predecessor predecessor in predecessors)
        {
            RequireEligible(predecessor.Block);
            int predecessorId = predecessor.Block.Id;
            if(!predecessorIds.Add(predecessorId))
            {
                throw new DomainException(ErrorCodes.DependencyDuplicate, $"Predecessor {predecessorId} is listed more than once.");
            }
            replacement.Add(FindUnchanged(predecessorId, predecessor.LagMinutes) ?? new Dependency(predecessorId, predecessor.LagMinutes));
        }
        this.dependencies.Clear();
        this.dependencies.AddRange(replacement);

        //An unchanged dependency keeps its instance, so that the store does not delete and insert the same row.
        Dependency? FindUnchanged(int predecessorId, int lagMinutes)
        {
            return this.dependencies.Find(d => d.PredecessorId == predecessorId && d.LagMinutes == lagMinutes);
        }
    }

    /// <summary>Puts the block into a published plan and reserves its minutes in the quota.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The block is not pending, belongs to another program or does not fit into the quota.</exception>
    public void Schedule(ScienceProgram? program)
    {
        RequireStatus("schedule", ObservationBlockStatus.Pending);
        RequireProgram(program);
        program?.Reserve(DurationMinutes);
        Status = ObservationBlockStatus.Scheduled;
    }

    /// <summary>Throws when the block cannot be moved within the plan.</summary>
    /// <exception cref="DomainException">The block is a target of opportunity or is not scheduled.</exception>
    public void RequireMovable()
    {
        RequireReplaceable();
        RequireStatus("move", ObservationBlockStatus.Scheduled);
    }

    /// <summary>Takes the block out of the plan and releases its minutes, so that it can be planned again.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <param name="reason">Why the blocks leave the plan.</param>
    /// <exception cref="DomainException">
    /// The block is not scheduled, belongs to another program or must keep its place, or the reason is not suitable.
    /// </exception>
    public void ReturnToPending(ScienceProgram? program, ReturnReason reason)
    {
        RequireStatus("return to pending", ObservationBlockStatus.Scheduled);
        RequireProgram(program);
        Guard.Defined(reason, ErrorCodes.ObReturnReasonInvalid, "Return reason");
        if(reason == ReturnReason.Failed)
        {
            throw new DomainException(ErrorCodes.ObReturnReasonInvalid, "A failure is recorded with Fail.");
        }
        if(reason is ReturnReason.Preempted or ReturnReason.Removed)
        {
            RequireReplaceable();
        }
        program?.Release(DurationMinutes);
        LastReturnReason = reason;
        Status = ObservationBlockStatus.Pending;
    }

    /// <summary>Throws when a predecessor is not completed or its lag has not passed yet.</summary>
    /// <param name="predecessors">Predecessors of the block.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">A predecessor is not completed, or its lag has not passed yet.</exception>
    public void RequirePredecessorsCompleted(IEnumerable<ObservationBlock> predecessors, DateTimeOffset now)
    {
        Dictionary<int, ObservationBlock> byId = predecessors.ToDictionary(p => p.Id);
        foreach(Dependency dependency in Dependencies)
        {
            if(!IsSatisfied(dependency))
            {
                throw new DomainException(
                    code: ErrorCodes.ObPredecessorIncomplete,
                    message: string.Create(
                        provider: CultureInfo.InvariantCulture,
                        handler: $"Observation block {Id} can start {dependency.LagMinutes} minutes after block {dependency.PredecessorId} completes."
                    ),
                    kind: DomainErrorKind.Conflict
                );
            }
        }

        bool IsSatisfied(Dependency dependency)
        {
            //Compared as a difference: the lag has no upper limit, so the sum may not be a valid time.
            DateTimeOffset? completedAt = byId[dependency.PredecessorId].CompletedAt;
            return completedAt is not null && (now - completedAt.Value).TotalMinutes >= dependency.LagMinutes;
        }
    }

    /// <summary>Records the start of the observation.</summary>
    /// <param name="startedAt">Actual start of the observation, UTC.</param>
    /// <exception cref="DomainException">The block is not scheduled, or the start is not a whole UTC minute.</exception>
    public void Start(DateTimeOffset startedAt)
    {
        RequireStatus("start", ObservationBlockStatus.Scheduled);
        StartedAt = Guard.UtcMinute(startedAt, nameof(startedAt));
        Status = ObservationBlockStatus.InProgress;
    }

    /// <summary>Records the end of the observation and turns the reserved minutes into used ones.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <param name="completedAt">Actual end of the observation, UTC.</param>
    /// <exception cref="DomainException">
    /// The block is not being observed or belongs to another program, or the end is before the start or is not a whole UTC minute.
    /// </exception>
    public void Complete(ScienceProgram? program, DateTimeOffset completedAt)
    {
        RequireStatus("complete", ObservationBlockStatus.InProgress);
        RequireProgram(program);
        Guard.UtcMinute(completedAt, nameof(completedAt));
        if(completedAt < StartedAt)
        {
            throw new DomainException(
                code: ErrorCodes.ObCompletedBeforeStart,
                message: string.Create(CultureInfo.InvariantCulture, $"Observation block {Id} cannot complete before it started at {StartedAt:O}.")
            );
        }
        program?.Consume(DurationMinutes);
        CompletedAt = completedAt;
        Status = ObservationBlockStatus.Completed;
    }

    /// <summary>Records a failed attempt and releases the minutes.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The block is not being observed or belongs to another program.</exception>
    /// <remarks>The block returns to the queue until it runs out of attempts, then it is abandoned.</remarks>
    public void Fail(ScienceProgram? program)
    {
        RequireStatus("fail", ObservationBlockStatus.InProgress);
        RequireProgram(program);
        program?.Release(DurationMinutes);
        FailedAttempts++;
        StartedAt = null;
        LastReturnReason = ReturnReason.Failed;
        Status = FailedAttempts < MaxFailedAttempts ? ObservationBlockStatus.Pending : ObservationBlockStatus.Abandoned;
    }

    /// <summary>Withdraws the block at the request of its owner and releases its minutes.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The observation has already begun or finished, or the block belongs to another program.</exception>
    public void Withdraw(ScienceProgram? program)
    {
        RequireStatus("withdraw", NotStarted);
        RequireProgram(program);
        ReleaseIfScheduled(program);
        Status = ObservationBlockStatus.Withdrawn;
    }

    /// <summary>Cancels the block because something it relies on will not happen, and releases its minutes.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <exception cref="DomainException">The observation has already begun or finished, or the block belongs to another program.</exception>
    public void Cancel(ScienceProgram? program)
    {
        RequireStatus("cancel", NotStarted);
        RequireProgram(program);
        ReleaseIfScheduled(program);
        Status = ObservationBlockStatus.Cancelled;
    }

    /// <summary>Tells whether the last night of the instance has passed without an observation.</summary>
    /// <param name="firstOpenNight">First night that has not ended; the earlier ones have passed.</param>
    /// <returns><c>true</c> if the last night of the instance has passed without an observation; otherwise, <c>false</c>.</returns>
    public bool CanBeMissed(DateOnly firstOpenNight)
    {
        return IsNotStarted && LastNight < firstOpenNight;
    }

    /// <summary>Marks an instance of a series as missed once all its nights have passed, and releases its minutes.</summary>
    /// <param name="program">Program that owns the block; null for a target of opportunity.</param>
    /// <param name="firstOpenNight">First night that has not ended; the earlier ones have passed.</param>
    /// <exception cref="DomainException">
    /// The block is not an instance of a series, can still be observed or its observation has already begun.
    /// </exception>
    public void Miss(ScienceProgram? program, DateOnly firstOpenNight)
    {
        RequireStatus("miss", NotStarted);
        if(LastNight is not DateOnly lastNight)
        {
            throw new DomainException(ErrorCodes.ObNotInSeries, $"Observation block {Id} is not an instance of a series.", DomainErrorKind.Conflict);
        }
        if(lastNight >= firstOpenNight)
        {
            throw new DomainException(
                code: ErrorCodes.ObIntervalNotPassed,
                message: string.Create(CultureInfo.InvariantCulture, $"Observation block {Id} can still be observed until {lastNight:yyyy-MM-dd}."),
                kind: DomainErrorKind.Conflict
            );
        }
        if(Status == ObservationBlockStatus.Scheduled)
        {
            //An observation cannot start after the end of its night, so the time reserved for it is released.
            ReturnToPending(program, ReturnReason.Expired);
        }
        Status = ObservationBlockStatus.Missed;
    }
    #endregion
}