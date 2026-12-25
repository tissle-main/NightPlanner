namespace NightPlanner.Planning.ScheduleImports;

public readonly record struct ImportedAssignment
{
    private readonly long startTicks;
    private readonly long endTicks;

    public int Index { get; }
    public int BlockId { get; }
    public int TelescopeId { get; }
    public int InstrumentId { get; }
    internal long EndTicks
    {
        get => this.endTicks;
    }
    public DateTimeOffset Start
    {
        get => new(this.startTicks, TimeSpan.Zero);
    }
    public DateTimeOffset End
    {
        get => new(this.endTicks, TimeSpan.Zero);
    }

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

    internal int CompareStart(ImportedAssignment other)
    {
        //Comparing ticks is cheaper in a sort than creating two DateTimeOffset values.
        return this.startTicks.CompareTo(other.startTicks);
    }
    internal int CompareEnd(ImportedAssignment other)
    {
        return this.endTicks.CompareTo(other.endTicks);
    }
}