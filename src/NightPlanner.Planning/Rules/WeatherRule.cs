using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class WeatherRule : StartRule
{
    #region Static
    private static bool IsSuitable(WeatherForecastHour hour, PlanningBlock block)
    {
        return !hour.IsSiteClosed && hour.CloudCover <= block.MaxCloudCover && hour.Seeing <= block.MaxSeeing;
    }
    #endregion

    #region Base
    public override string Code
    {
        get => RuleCodes.Weather;
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Weather;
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
        return "The site is closed, or the forecast is missing or worse than the block allows.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        //Suitable hours that follow one another form one interval; a missing hour breaks it.
        List<StartRange> ranges = [];
        DateTimeOffset? runStart = null;
        DateTimeOffset runEnd = default;
        foreach(WeatherForecastHour hour in plan.Conditions.Weather)
        {
            if(!IsSuitable(hour, block))
            {
                continue;
            }
            if(StartsNewRun(hour))
            {
                CloseRun();
                runStart = hour.Start;
            }
            runEnd = hour.End;
        }
        CloseRun();
        return starts.Intersect(StartWindows.Of(ranges));

        bool StartsNewRun(WeatherForecastHour hour)
        {
            return runStart is null || hour.Start != runEnd;
        }

        void CloseRun()
        {
            if(runStart is DateTimeOffset start)
            {
                ranges.Add(new StartRange(plan.Conditions.MinuteOf(start), plan.Conditions.MinuteOf(runEnd) - block.DurationMinutes));
            }
        }
    }
    #endregion
}