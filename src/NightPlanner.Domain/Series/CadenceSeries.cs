using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.Series;

public sealed class CadenceSeries(int programId, int instanceCount, int periodNights, int toleranceNights, DateOnly anchorNight)
{
    #region Static
    private const int AllowedMissesDivisor = 3;
    public const int MinInstances = 2;
    public const int MaxInstances = 20;
    public const int MinPeriodNights = 1;
    public const int MaxPeriodNights = 30;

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
    public static bool IsFailed(int instanceCount, int missedCount)
    {
        return missedCount > instanceCount / AllowedMissesDivisor;
    }
    #endregion

    #region Instance
    public int Id { get; internal init; }
    public int ProgramId { get; private set; } = programId;
    public int InstanceCount { get; private set; } = Guard.InRange(
        value: instanceCount,
        min: MinInstances,
        max: MaxInstances,
        code: ErrorCodes.SeriesInstancesInvalid,
        name: "Number of instances"
    );
    public int PeriodNights { get; private set; } = Guard.InRange(
        value: periodNights,
        min: MinPeriodNights,
        max: MaxPeriodNights,
        code: ErrorCodes.SeriesPeriodInvalid,
        name: "Period nights"
    );
    public int ToleranceNights { get; private set; } = RequireTolerance(toleranceNights, periodNights);
    public DateOnly AnchorNight { get; private set; } = RequireAnchor(anchorNight, instanceCount, periodNights, toleranceNights);
    public SeriesStatus Status { get; private set; } = SeriesStatus.Active;

    public NightRange NightsOf(int index)
    {
        DateOnly middle = AnchorNight.AddDays(index * PeriodNights);
        return new NightRange(middle.AddDays(-ToleranceNights), middle.AddDays(ToleranceNights));
    }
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