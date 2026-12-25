using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class MoonRule : StartRule
{
    #region Static
    private const double ToleranceDeg = 1e-9;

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
    private static DateTimeOffset HourOf(DateTimeOffset time)
    {
        return new DateTimeOffset(time.Year, time.Month, time.Day, time.Hour, 0, 0, TimeSpan.Zero);
    }
    #endregion

    #region Base
    public override string Code
    {
        get => "I14";
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Moon;
    }
    public override bool DependsOnPlan
    {
        get => false;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return "The Moon is too bright or too close to the target, or there is no data about it.";
    }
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