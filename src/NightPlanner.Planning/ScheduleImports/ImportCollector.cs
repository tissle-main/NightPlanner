namespace NightPlanner.Planning.ScheduleImports;

public sealed class ImportCollector(ImportReferences thisKnown, int thisLimit, DateTimeOffset? thisNow = null, int expectedCount = 0)
{
    private readonly List<InvalidRecord> firstInvalid = [];
    private ImportedAssignment[] valid = new ImportedAssignment[expectedCount];
    private int validCount;
    private int invalidCount;

    public int RecordCount
    {
        get => this.validCount + this.invalidCount;
    }
    public ArraySegment<ImportedAssignment> Valid
    {
        get => new(this.valid, 0, this.validCount);
    }
    public Excerpt<InvalidRecord> InvalidRecords
    {
        get => new(this.invalidCount, this.firstInvalid);
    }

    public void Add(ImportRecord record)
    {
        List<string> errors = ImportRecordCheck.FindErrors(record, thisKnown, thisNow);
        if(errors.Count > 0)
        {
            this.invalidCount++;
            if(this.firstInvalid.Count < thisLimit)
            {
                this.firstInvalid.Add(new InvalidRecord(record.Index, record.BlockId, errors));
            }
            return;
        }
        if(this.validCount == this.valid.Length)
        {
            Array.Resize(ref this.valid, Math.Max(1024, 2 * this.valid.Length));
        }
        this.valid[this.validCount++] = new ImportedAssignment(
            index: record.Index,
            blockId: (int)record.BlockId.GetValueOrDefault(),
            telescopeId: (int)record.TelescopeId.GetValueOrDefault(),
            instrumentId: (int)record.InstrumentId.GetValueOrDefault(),
            start: record.Start.GetValueOrDefault(),
            end: record.End.GetValueOrDefault()
        );
    }
}