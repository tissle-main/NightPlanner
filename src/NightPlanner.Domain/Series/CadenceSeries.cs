using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.Series;

/// <summary>Repeated observation of a target: a fixed number of instances at regular intervals of nights.</summary>
/// <param name="programId">Program that owns the series.</param>
/// <param name="instanceCount">Number of instances.</param>
/// <param name="periodNights">Nights between neighbouring instances.</param>
/// <param name="toleranceNights">How many nights earlier or later than its middle night an instance can be observed.</param>
/// <param name="anchorNight">Middle night of the first instance.</param>
public sealed class CadenceSeries(int programId, int instanceCount, int periodNights, int toleranceNights, DateOnly anchorNight)
{
    #region Static
    /// <summary>Part of the instances that may be missed: one out of this many.</summary>
    private const int AllowedMissesDivisor = 3;

    /// <summary>Smallest number of instances.</summary>
    public const int MinInstances = 2;

    /// <summary>Largest number of instances.</summary>
    public const int MaxInstances = 20;

    /// <summary>Shortest period, in nights.</summary>
    public const int MinPeriodNights = 1;

    /// <summary>Longest period, in nights.</summary>
    public const int MaxPeriodNights = 30;

    /// <summary>Requires a tolerance with which the nights of neighbouring instances do not overlap.</summary>
    /// <param name="toleranceNights">How many nights earlier or later than its middle night an instance can be observed.</param>
    /// <param name="periodNights">Nights between neighbouring instances.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The tolerance is negative or too large for the period.</exception>
    private static int RequireTolerance(int toleranceNights, int periodNights)
    {
        if(!IsWithinPeriod())
        {
            throw new DomainException(
                code: ErrorCodes.SeriesToleranceInvalid,
                message: "The tolerance must not be negative, and twice the tolerance must be less than the period."
            );
        }
        return toleranceNights;

        bool IsWithinPeriod()
        {
            //Compared without a multiplication: twice a large number does not fit into int.
            return toleranceNights >= 0 && toleranceNights < periodNights - toleranceNights;
        }
    }

    /// <summary>Requires an anchor with which all the nights of the series fit into the calendar.</summary>
    /// <param name="anchorNight">Middle night of the first instance.</param>
    /// <param name="instanceCount">Number of instances in the series.</param>
    /// <param name="periodNights">Nights between neighbouring instances.</param>
    /// <param name="toleranceNights">How many nights earlier or later than its middle night an instance can be observed.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">Some of the nights are outside the calendar.</exception>
    private static DateOnly RequireAnchor(DateOnly anchorNight, int instanceCount, int periodNights, int toleranceNights)
    {
        long first = (long)anchorNight.DayNumber - toleranceNights;
        long last = anchorNight.DayNumber + ((instanceCount - 1L) * periodNights) + toleranceNights;
        if(IsOutsideCalendar())
        {
            throw new DomainException(ErrorCodes.SeriesAnchorInvalid, "The nights of the series are outside the calendar.");
        }
        return anchorNight;

        bool IsOutsideCalendar()
        {
            return first < DateOnly.MinValue.DayNumber || last > DateOnly.MaxValue.DayNumber;
        }
    }

    /// <summary>Tells whether too many instances were missed for the series to be useful.</summary>
    /// <param name="instanceCount">Number of instances in the series.</param>
    /// <param name="missedCount">Number of missed instances.</param>
    /// <returns><c>true</c> if too many instances were missed for the series to be useful; otherwise, <c>false</c>.</returns>
    public static bool IsFailed(int instanceCount, int missedCount)
    {
        return missedCount > instanceCount / AllowedMissesDivisor;
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Program that owns the series.</summary>
    public int ProgramId { get; private set; } = programId;

    /// <summary>Number of instances.</summary>
    public int InstanceCount { get; private set; } = Guard.InRange(
        value: instanceCount,
        min: MinInstances,
        max: MaxInstances,
        code: ErrorCodes.SeriesInstancesInvalid,
        name: "Number of instances"
    );

    /// <summary>Nights between neighbouring instances.</summary>
    public int PeriodNights { get; private set; } = Guard.InRange(
        value: periodNights,
        min: MinPeriodNights,
        max: MaxPeriodNights,
        code: ErrorCodes.SeriesPeriodInvalid,
        name: "Period nights"
    );

    /// <summary>How many nights earlier or later than its middle night an instance can be observed.</summary>
    public int ToleranceNights { get; private set; } = RequireTolerance(toleranceNights, periodNights);

    /// <summary>Middle night of the first instance.</summary>
    public DateOnly AnchorNight { get; private set; } = RequireAnchor(anchorNight, instanceCount, periodNights, toleranceNights);

    /// <summary>Current state of the series.</summary>
    public SeriesStatus Status { get; private set; } = SeriesStatus.Active;

    /// <summary>Returns the nights on which the instance with this zero-based index can be observed.</summary>
    /// <param name="index">Zero-based position of the instance in the series.</param>
    /// <returns>The nights on which the instance with this zero-based index can be observed.</returns>
    public NightRange NightsOf(int index)
    {
        DateOnly middle = AnchorNight.AddDays(index * PeriodNights);
        return new NightRange(middle.AddDays(-ToleranceNights), middle.AddDays(ToleranceNights));
    }

    /// <summary>Throws when the first instance could be observed before the next night.</summary>
    /// <param name="nextNight">Earliest night on which the series can start.</param>
    /// <exception cref="DomainException">The series would start too early.</exception>
    public void RequireNotBefore(DateOnly nextNight)
    {
        DateOnly first = NightsOf(0).First;
        if(first < nextNight)
        {
            throw new DomainException(
                code: ErrorCodes.SeriesAnchorTooEarly,
                message: string.Create(
                    provider: CultureInfo.InvariantCulture,
                    handler: $"The series would start on {first:yyyy-MM-dd}, before the next night, {nextNight:yyyy-MM-dd}."
                )
            );
        }
    }

    /// <summary>Creates the blocks of all the instances from a template.</summary>
    /// <param name="template">Common properties of the instances.</param>
    /// <param name="submittedAt">Moment of submission.</param>
    /// <returns>The new blocks in the order of the instances.</returns>
    public IReadOnlyList<ObservationBlock> CreateInstances(SeriesTemplate template, DateTimeOffset submittedAt)
    {
        return Enumerable.Range(0, InstanceCount).Select(Create).ToList();

        ObservationBlock Create(int index)
        {
            ObservationBlock instance = new(
                programId: ProgramId,
                targetId: template.TargetId,
                durationMinutes: template.DurationMinutes,
                requiredCapabilities: template.RequiredCapabilities,
                maxCloudCover: template.MaxCloudCover,
                maxSeeing: template.MaxSeeing,
                earliestStart: null,
                latestStart: null,
                submittedAt: submittedAt,
                maxMoonIllumination: template.MaxMoonIllumination,
                minMoonDistanceDeg: template.MinMoonDistanceDeg
            );
            instance.JoinSeries(Id, index, NightsOf(index));
            return instance;
        }
    }

    /// <summary>Marks the overdue instances as missed and, if the series has failed, cancels the ones that have not started.</summary>
    /// <param name="instances">Observation blocks of the series.</param>
    /// <param name="program">Program that owns the series.</param>
    /// <param name="firstOpenNight">First night that has not ended; the earlier ones have passed.</param>
    /// <returns>The missed and cancelled instances.</returns>
    /// <exception cref="DomainException">The instances belong to another program.</exception>
    public SeriesExpiry Expire(IReadOnlyList<ObservationBlock> instances, ScienceProgram program, DateOnly firstOpenNight)
    {
        //An instance that was being observed when the series failed can return to pending later. It is cancelled like the others.
        bool failedBefore = Status == SeriesStatus.Failed;
        List<ObservationBlock> missed = [];
        if(!failedBefore)
        {
            missed = instances.Where(i => i.CanBeMissed(firstOpenNight)).ToList();
            foreach(ObservationBlock instance in missed)
            {
                instance.Miss(program, firstOpenNight);
            }
            int missedCount = instances.Count(i => i.Status == ObservationBlockStatus.Missed);
            if(!IsFailed(InstanceCount, missedCount))
            {
                return new SeriesExpiry(missed, [], HasFailed: false);
            }
        }
        List<ObservationBlock> cancelled = instances.Where(i => i.IsNotStarted).ToList();
        foreach(ObservationBlock instance in cancelled)
        {
            instance.Cancel(program);
        }
        Status = SeriesStatus.Failed;
        return new SeriesExpiry(missed, cancelled, HasFailed: !failedBefore);
    }
    #endregion
}