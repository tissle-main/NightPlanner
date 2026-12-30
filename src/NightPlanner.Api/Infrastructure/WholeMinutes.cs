namespace NightPlanner.Api.Infrastructure;

/// <summary>Conversion of moments to the precision of the domain.</summary>
internal static class WholeMinutes
{
    /// <summary>Drops the seconds and smaller parts.</summary>
    /// <param name="time">Moment to convert.</param>
    /// <returns>The start of the minute that contains the moment.</returns>
    public static DateTimeOffset ToWholeMinute(this DateTimeOffset time)
    {
        return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
    }
}