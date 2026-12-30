namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Collects the records of a file and separates the invalid ones.</summary>
/// <param name="thisKnown">Identifiers that records may refer to.</param>
/// <param name="thisLimit">Largest number of items in each list of the report.</param>
/// <param name="thisNow">Current time; observations must have ended by it. Null when the time is not checked.</param>
/// <param name="expectedCount">Expected number of records, by which the memory is reserved.</param>
public sealed class ImportCollector(ImportReferences thisKnown, int thisLimit, DateTimeOffset? thisNow = null, int expectedCount = 0)
{
    /// <summary>First invalid records, for the report.</summary>
    private readonly List<InvalidRecord> firstInvalid = [];

    /// <summary>Buffer for valid assignments, which grows as needed.</summary>
    private ImportedAssignment[] valid = new ImportedAssignment[expectedCount];

    /// <summary>Number of valid assignments in the buffer.</summary>
    private int validCount;

    /// <summary>Number of all the invalid records.</summary>
    private int invalidCount;

    /// <summary>Number of all the records.</summary>
    public int RecordCount
    {
        get => this.validCount + this.invalidCount;
    }

    /// <summary>Valid assignments; the order can be changed by later steps.</summary>
    public ArraySegment<ImportedAssignment> Valid
    {
        get => new(this.valid, 0, this.validCount);
    }

    /// <summary>Invalid records with their total number.</summary>
    public Excerpt<InvalidRecord> InvalidRecords
    {
        get => new(this.invalidCount, this.firstInvalid);
    }

    /// <summary>Checks a record and stores it.</summary>
    /// <param name="record">Record to add.</param>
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