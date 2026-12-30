namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Valid assignment from a file in a compact form.</summary>
public readonly record struct ImportedAssignment
{
    /// <summary>Start in UTC ticks.</summary>
    private readonly long startTicks;

    /// <summary>End in UTC ticks.</summary>
    private readonly long endTicks;

    /// <summary>Zero-based position in the file.</summary>
    public int Index { get; }

    /// <summary>Observed block.</summary>
    public int BlockId { get; }

    /// <summary>Telescope that made the observation.</summary>
    public int TelescopeId { get; }

    /// <summary>Instrument that made the observation.</summary>
    public int InstrumentId { get; }

    /// <summary>End in UTC ticks.</summary>
    internal long EndTicks
    {
        get => this.endTicks;
    }

    /// <summary>Start of the observation, UTC.</summary>
    public DateTimeOffset Start
    {
        get => new(this.startTicks, TimeSpan.Zero);
    }

    /// <summary>End of the observation, UTC, exclusive.</summary>
    public DateTimeOffset End
    {
        get => new(this.endTicks, TimeSpan.Zero);
    }

    /// <summary>Creates an assignment from checked values.</summary>
    /// <param name="index">Zero-based position in the file.</param>
    /// <param name="blockId">Observed block.</param>
    /// <param name="telescopeId">Telescope that made the observation.</param>
    /// <param name="instrumentId">Instrument that made the observation.</param>
    /// <param name="start">Start of the observation, UTC.</param>
    /// <param name="end">End of the observation, UTC, exclusive.</param>
    public ImportedAssignment(int index, int blockId, int telescopeId, int instrumentId, DateTimeOffset start, DateTimeOffset end)
    {
        //Ticks instead of DateTimeOffset make the structure 32 bytes long instead of 48: an import has up to a million of them.
        Index = index;
        BlockId = blockId;
        TelescopeId = telescopeId;
        InstrumentId = instrumentId;
        this.startTicks = start.UtcTicks;
        this.endTicks = end.UtcTicks;
    }

    /// <summary>Compares the starts of two assignments.</summary>
    /// <param name="other">Assignment to compare with.</param>
    /// <returns>A negative number if this one is earlier, a positive one if it is later, or zero if they are equal.</returns>
    internal int CompareStart(ImportedAssignment other)
    {
        //Comparing ticks is cheaper in a sort than creating two DateTimeOffset values.
        return this.startTicks.CompareTo(other.startTicks);
    }

    /// <summary>Compares the ends of two assignments.</summary>
    /// <param name="other">Assignment to compare with.</param>
    /// <returns>A negative number if this one is earlier, a positive one if it is later, or zero if they are equal.</returns>
    internal int CompareEnd(ImportedAssignment other)
    {
        return this.endTicks.CompareTo(other.endTicks);
    }
}