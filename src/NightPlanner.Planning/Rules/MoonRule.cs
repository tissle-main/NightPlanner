using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires the illumination of the Moon and the distance to it to suit the block during the whole observation.</summary>
internal sealed class MoonRule : StartRule
{
    #region Static
    /// <summary>Difference in degrees that counts as a rounding error.</summary>
    private const double ToleranceDeg = 1e-9;

    /// <summary>Tells whether the block can be observed during the hour; an hour without data is not suitable.</summary>
    /// <param name="hour">Data about the Moon for the hour; null when there is none.</param>
    /// <param name="block">Block with the limits to check.</param>
    /// <param name="target">Direction to the target.</param>
    /// <returns><c>true</c> if the block can be observed during the hour; otherwise, <c>false</c>.</returns>
    private static bool IsSuitable(MoonHour? hour, PlanningBlock block, SkyDirection target)
    {
        if(hour is null)
        {
            return false;
        }
        if(!hour.IsUp)
        {
            return true;
        }
        if(hour.Illumination > block.MaxMoonIllumination)
        {
            return false;
        }
        if(block.MinMoonDistanceDeg is not double minDistance)
        {
            return true;
        }
        SkyDirection moon = new(hour.RightAscensionDeg, hour.DeclinationDeg);

        //Coordinates are not exact numbers: a distance equal to the limit must not fail because of rounding.
        return target.DegreesTo(moon) >= minDistance - ToleranceDeg;
    }

    /// <summary>Returns the start of the hour that contains the moment.</summary>
    /// <param name="time">Moment to convert, UTC.</param>
    /// <returns>The start of the hour that contains the moment.</returns>
    private static DateTimeOffset HourOf(DateTimeOffset time)
    {
        return new DateTimeOffset(time.Year, time.Month, time.Day, time.Hour, 0, 0, TimeSpan.Zero);
    }
    #endregion

    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => "I14";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Moon;
    }

    /// <inheritdoc />
    public override bool DependsOnPlan
    {
        get => false;
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return "The Moon is too bright or too close to the target, or there is no data about it.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        if(!block.HasMoonLimits)
        {
            return starts;
        }
        NightConditions conditions = plan.Conditions;
        SkyDirection target = conditions.DirectionOf(block.TargetId);
        List<StartRange> blocked = [];
        for(DateTimeOffset hour = HourOf(conditions.Snapshot.Night.Start); hour < conditions.Snapshot.Night.End; hour = hour.AddHours(1))
        {
            if(!IsSuitable(conditions.MoonAt(hour), block, target))
            {
                blocked.Add(BlockedStarts.Of(conditions.MinuteOf(hour), conditions.MinuteOf(hour.AddHours(1)), block.DurationMinutes));
            }
        }
        return starts.Except(StartWindows.Of(blocked));
    }
    #endregion
}