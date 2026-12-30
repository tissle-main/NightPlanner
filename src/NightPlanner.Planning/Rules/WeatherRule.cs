using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires suitable weather during the whole observation; time without a forecast is not suitable.</summary>
internal sealed class WeatherRule : StartRule
{
    #region Static
    /// <summary>Tells whether the block can be observed in the weather of the hour.</summary>
    /// <param name="hour">Forecast for the hour.</param>
    /// <param name="block">Block with the limits to check.</param>
    /// <returns><c>true</c> if the block can be observed in the weather of the hour; otherwise, <c>false</c>.</returns>
    private static bool IsSuitable(WeatherForecastHour hour, PlanningBlock block)
    {
        return !hour.IsSiteClosed && hour.CloudCover <= block.MaxCloudCover && hour.Seeing <= block.MaxSeeing;
    }
    #endregion

    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => RuleCodes.Weather;
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Weather;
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
        return "The site is closed, or the forecast is missing or worse than the block allows.";
    }

    /// <inheritdoc />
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