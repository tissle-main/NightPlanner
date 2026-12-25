using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.ObservationBlocks;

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
    public const int MinDurationMinutes = 5;
    public const int MaxDurationMinutes = 480;
    public const int MaxFailedAttempts = 3;
    public const double MaxMoonDistanceDeg = 180d;

    private static readonly ObservationBlockStatus[] NotStarted = [ObservationBlockStatus.Pending, ObservationBlockStatus.Scheduled];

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
    private static decimal? RequireMoonIllumination(decimal? value)
    {
        if(value is not decimal illumination)
        {
            return null;
        }
        return Guard.InRange(illumination, Limits.PercentMin, Limits.PercentMax, ErrorCodes.ObMaxMoonIlluminationInvalid, "Max Moon illumination");
    }
    private static double? RequireMoonDistance(double? value)
    {
        if(value is not double distance)
        {
            return null;
        }
        return Guard.InRange(distance, 0d, MaxMoonDistanceDeg, ErrorCodes.ObMinMoonDistanceInvalid, "Min Moon distance");
    }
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
    private readonly List<Dependency> dependencies = [];

    public int Id { get; internal init; }
    public int? ProgramId { get; private set; } = RequireOwner(programId, earliestStart);
    public int TargetId { get; private set; } = targetId;
    public int DurationMinutes { get; private set; } = Guard.InRange(
        value: durationMinutes,
        min: MinDurationMinutes,
        max: MaxDurationMinutes,
        code: ErrorCodes.ObDurationInvalid,
        name: "Duration minutes"
    );
    public IReadOnlyList<string> RequiredCapabilities { get; private set; } = Capabilities.Normalize(
        capabilities: requiredCapabilities,
        code: ErrorCodes.ObCapabilityInvalid
    );
    public decimal MaxCloudCover { get; private set; } = Guard.InRange(
        value: maxCloudCover,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.ObMaxCloudCoverInvalid,
        name: "Max cloud cover"
    );
    public decimal MaxSeeing { get; private set; } = Guard.Positive(maxSeeing, ErrorCodes.ObMaxSeeingInvalid, "Max seeing");
    public decimal? MaxMoonIllumination { get; private set; } = RequireMoonIllumination(maxMoonIllumination);
    public double? MinMoonDistanceDeg { get; private set; } = RequireMoonDistance(minMoonDistanceDeg);
    public DateTimeOffset? EarliestStart { get; private set; } = RequireEarliestStart(earliestStart, latestStart);
    public DateTimeOffset? LatestStart { get; private set; } = RequireLatestStart(earliestStart, latestStart);
    public DateTimeOffset SubmittedAt { get; private set; } = Guard.UtcMinute(submittedAt, nameof(submittedAt));
    public ObservationBlockStatus Status { get; private set; } = ObservationBlockStatus.Pending;
    public int FailedAttempts { get; private set; }
    public ReturnReason? LastReturnReason { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public int? SeriesId { get; private set; }
    public int? SeriesIndex { get; private set; }
    public DateOnly? FirstNight { get; private set; }
    public DateOnly? LastNight { get; private set; }
    public bool IsTimeCritical
    {
        get => EarliestStart is not null || SeriesId is not null;
    }
    public bool IsTargetOfOpportunity
    {
        get => ProgramId is null;
    }
    public bool IsNotStarted
    {
        get => NotStarted.Contains(Status);
    }
    public bool IsExecuted
    {
        get => Status is ObservationBlockStatus.InProgress or ObservationBlockStatus.Completed;
    }
    public IReadOnlyList<Dependency> Dependencies
    {
        get => this.dependencies;
    }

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
    private void ReleaseIfScheduled(ScienceProgram? program)
    {
        if(Status == ObservationBlockStatus.Scheduled)
        {
            program?.Release(DurationMinutes);
        }
    }

    internal void JoinSeries(int seriesId, int index, NightRange nights)
    {
        SeriesId = seriesId;
        SeriesIndex = index;
        FirstNight = nights.First;
        LastNight = nights.Last;
    }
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
    public void Schedule(ScienceProgram? program)
    {
        RequireStatus("schedule", ObservationBlockStatus.Pending);
        RequireProgram(program);
        program?.Reserve(DurationMinutes);
        Status = ObservationBlockStatus.Scheduled;
    }
    public void RequireMovable()
    {
        RequireReplaceable();
        RequireStatus("move", ObservationBlockStatus.Scheduled);
    }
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
    public void Start(DateTimeOffset startedAt)
    {
        RequireStatus("start", ObservationBlockStatus.Scheduled);
        StartedAt = Guard.UtcMinute(startedAt, nameof(startedAt));
        Status = ObservationBlockStatus.InProgress;
    }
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
    public void Withdraw(ScienceProgram? program)
    {
        RequireStatus("withdraw", NotStarted);
        RequireProgram(program);
        ReleaseIfScheduled(program);
        Status = ObservationBlockStatus.Withdrawn;
    }
    public void Cancel(ScienceProgram? program)
    {
        RequireStatus("cancel", NotStarted);
        RequireProgram(program);
        ReleaseIfScheduled(program);
        Status = ObservationBlockStatus.Cancelled;
    }
    public bool CanBeMissed(DateOnly firstOpenNight)
    {
        return IsNotStarted && LastNight < firstOpenNight;
    }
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