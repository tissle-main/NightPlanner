namespace NightPlanner.Api.Infrastructure;

internal static class WholeMinutes
{
    public static DateTimeOffset ToWholeMinute(this DateTimeOffset time)
    {
        return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
    }
}