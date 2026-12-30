using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Targets;

/// <summary>Part of a night during which a target can be observed from the site.</summary>
/// <param name="targetId">Visible target.</param>
/// <param name="nightId">Night the window belongs to.</param>
/// <param name="start">Start of the visibility, UTC.</param>
/// <param name="end">End of the visibility, UTC, exclusive.</param>
public sealed class VisibilityWindow(int targetId, int nightId, DateTimeOffset start, DateTimeOffset end)
{
    /// <summary>Identifier assigned by the database.</summary>
    public long Id { get; private set; }

    /// <summary>Visible target.</summary>
    public int TargetId { get; private set; } = targetId;

    /// <summary>Night the window belongs to.</summary>
    public int NightId { get; private set; } = nightId;

    /// <summary>Start of the visibility, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));

    /// <summary>End of the visibility, UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);

    /// <summary>Time of the visibility as an interval.</summary>
    public TimeInterval Interval
    {
        get => new(Start, End);
    }
}