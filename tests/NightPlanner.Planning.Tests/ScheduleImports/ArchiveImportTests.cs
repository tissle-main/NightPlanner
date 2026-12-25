using CsCheck;
using NightPlanner.Domain.Archive;
using NightPlanner.Planning.ScheduleImports;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.ScheduleImports;

public sealed class ArchiveImportTests
{
    #region Static
    private const int Limit = 1000;
    private const int LargeCount = 200_000;
    private const int MaxBlockId = 60;

    private static readonly ImportReferences Known = new(
        BlockIds: Enumerable.Range(1, LargeCount).ToHashSet(),
        TelescopeIds: Enumerable.Range(1, 3).ToHashSet(),
        InstrumentIds: Enumerable.Range(1, 9).ToHashSet()
    );
    private static readonly Gen<(int, int, int, int, int)> Row = Gen.Select(
        gen1: Gen.Int[1, MaxBlockId],
        gen2: Gen.Int[1, 3],
        gen3: Gen.Int[1, 9],
        gen4: Gen.Int[0, 60],
        gen5: Gen.Int[1, 12]
    );
    private static readonly Gen<ImportRecord[]> Files = Row.Array[0, 16].Select(rows =>
    {
        return rows.Select(
            selector: static ImportRecord((int, int, int, int, int) row, int index) =>
            {
                (int block, int telescope, int instrument, int start, int duration) = row;
                return Record(index, block, start, start + duration, telescope, instrument);
            }
        ).ToArray();
    });

    private static ImportRecord Record(int index, int block, int start, int end, int telescope = 1, int instrument = 1)
    {
        return new ImportRecord(index, block, telescope, instrument, Nights.At(start), Nights.At(end));
    }
    private static ImportRecord[] SpecificationExample()
    {
        //R1 22:00-01:00, R2 22:30-23:00, R3 23:00-23:30, R4 23:15-00:00, R5 00:00-00:30 as blocks 1 to 5.
        return
        [
            Record(0, block: 1, start: 0, end: 180),
            Record(1, block: 2, start: 30, end: 60),
            Record(2, block: 3, start: 60, end: 90),
            Record(3, block: 4, start: 75, end: 120),
            Record(4, block: 5, start: 120, end: 150),
        ];
    }
    private static ArchivedAssignment Archived(int block, int start, int end, int telescope = 1, int instrument = 1)
    {
        return new ArchivedAssignment(block, telescope, instrument, Nights.At(start), Nights.At(end));
    }
    private static List<ArchivedAssignment> Archive(ArchiveImportResult result)
    {
        return result.Kept.Select(a => new ArchivedAssignment(a.BlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)).ToList();
    }
    private static ImportedAssignment[] ValidOf(ImportRecord[] records)
    {
        ImportCollector collector = new(Known, Limit);
        foreach(ImportRecord record in records)
        {
            collector.Add(record);
        }
        return collector.Valid.ToArray();
    }
    private static async Task<ArchiveImportResult> ImportAsync(
        ImportRecord[] records,
        ImportPolicy policy,
        IReadOnlyList<ArchivedAssignment> archive,
        int limit = Limit
    )
    {
        ImportCollector collector = new(Known, limit);
        foreach(ImportRecord record in records)
        {
            collector.Add(record);
        }
        ArchiveImport import = new(collector, limit);
        await import.CompareBlocksAsync(archive.OrderBy(a => a.ObservationBlockId).ToAsyncEnumerable(), CancellationToken.None);
        await import.CompareTelescopesAsync(
            archiveByTelescope: archive.OrderBy(a => a.TelescopeId).ThenBy(a => a.Start).ToAsyncEnumerable(),
            cancellationToken: CancellationToken.None
        );
        await import.CompareInstrumentsAsync(
            archiveByInstrument: archive.OrderBy(a => a.InstrumentId).ThenBy(a => a.Start).ToAsyncEnumerable(),
            cancellationToken: CancellationToken.None
        );
        return import.Select(policy);
    }
    private static string Describe(ArchiveImportResult result)
    {
        return string.Join(' ', result.Kept.Select(a => a.Index).Order());
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(ImportPolicy.RejectAll, "", true)]
    [Arguments(ImportPolicy.SkipConflicting, "", false)]
    [Arguments(ImportPolicy.MaximizeKept, "1 2 4", false)]
    public async Task Select_KeepsRecordsOfPolicy_ForSpecificationExample(ImportPolicy policy, string expected, bool isRejected)
    {
        //Act
        ArchiveImportResult result = await ImportAsync(SpecificationExample(), policy, archive: []);

        //Assert
        await Assert.That(Describe(result)).IsEqualTo(expected);
        await Assert.That(result.IsRejected).IsEqualTo(isRejected);
    }

    [Test]
    [Arguments(ImportPolicy.RejectAll, "")]
    [Arguments(ImportPolicy.SkipConflicting, "4")]
    [Arguments(ImportPolicy.MaximizeKept, "0 4")]
    public async Task Select_TreatsKindsOfConflicts_ByPolicy(ImportPolicy policy, string expected)
    {
        //Arrange: 0 and 1 overlap on a telescope, 1 and 2 share an instrument, 3 and 5 a block, 4 is free.
        ImportRecord[] records =
        [
            Record(0, block: 1, start: 0, end: 60, telescope: 1, instrument: 1),
            Record(1, block: 2, start: 30, end: 90, telescope: 1, instrument: 2),
            Record(2, block: 3, start: 80, end: 120, telescope: 2, instrument: 2),
            Record(3, block: 4, start: 200, end: 220, telescope: 1, instrument: 1),
            Record(4, block: 5, start: 220, end: 240, telescope: 1, instrument: 1),
            Record(5, block: 4, start: 300, end: 320, telescope: 1, instrument: 1),
        ];

        //Act
        ArchiveImportResult result = await ImportAsync(records, policy, archive: []);

        //Assert
        await Assert.That(Describe(result)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(ImportPolicy.RejectAll)]
    [Arguments(ImportPolicy.SkipConflicting)]
    [Arguments(ImportPolicy.MaximizeKept)]
    public async Task Select_KeepsEverything_WhenIntervalsOnlyTouch_AndIgnoresInvalidRecords(ImportPolicy policy)
    {
        //Arrange
        ImportRecord[] records =
        [
            Record(0, block: 1, start: 0, end: 60),
            Record(1, block: 2, start: 60, end: 60),
            Record(2, block: 3, start: 60, end: 120),
        ];

        //Act
        ArchiveImportResult result = await ImportAsync(records, policy, [Archived(4, start: 120, end: 180), Archived(5, start: -30, end: 0)]);

        //Assert
        await Assert.That(Describe(result)).IsEqualTo("0 2");
        await Assert.That((result.IsRejected, result.ArchiveConflicts.Total)).IsEqualTo((false, 0L));
        await Assert.That(result.Report.InvalidRecords.Total).IsEqualTo(1);
    }

    [Test]
    [Arguments(ImportPolicy.RejectAll, "")]
    [Arguments(ImportPolicy.SkipConflicting, "4")]
    [Arguments(ImportPolicy.MaximizeKept, "4")]
    public async Task Select_ComparesRecordsWithArchive(ImportPolicy policy, string expected)
    {
        //Arrange: 0 is archived already, 1 repeats a block, 2 overlaps on the telescope, 3 shares an instrument, 4 is free.
        ArchivedAssignment[] archive = [Archived(1, start: 0, end: 60), Archived(2, start: 100, end: 160)];
        ImportRecord[] records =
        [
            Record(0, block: 1, start: 0, end: 60),
            Record(1, block: 2, start: 300, end: 360),
            Record(2, block: 3, start: 150, end: 200, instrument: 2),
            Record(3, block: 4, start: 159, end: 165, telescope: 2),
            Record(4, block: 5, start: 200, end: 260),
        ];

        //Act
        ArchiveImportResult result = await ImportAsync(records, policy, archive);
        IEnumerable<string> conflicts = result.ArchiveConflicts.Items.Select(c => $"{c.Imported.Index}-{c.Archived.ObservationBlockId}");

        //Assert
        await Assert.That(Describe(result)).IsEqualTo(expected);
        await Assert.That(result.AlreadyArchivedCount).IsEqualTo(1);
        await Assert.That(result.ArchiveConflicts.Total).IsEqualTo(3);
        await Assert.That(string.Join(' ', conflicts)).IsEqualTo("1-2 2-2 3-2");
    }

    [Test]
    [Arguments(ImportPolicy.RejectAll)]
    [Arguments(ImportPolicy.SkipConflicting)]
    [Arguments(ImportPolicy.MaximizeKept)]
    public async Task Select_KeepsNothing_OfEmptyFile(ImportPolicy policy)
    {
        //Act
        ArchiveImportResult result = await ImportAsync([], policy, [Archived(1, start: 0, end: 60)]);

        //Assert
        await Assert.That((result.Kept.Count, result.IsRejected, result.Report.RecordCount)).IsEqualTo((0, false, 0));
    }

    [Test]
    public async Task Add_RejectsRecordsThatHaveNotEnded()
    {
        //Arrange
        ImportCollector collector = new(Known, Limit, Nights.At(60));

        //Act
        collector.Add(Record(0, block: 1, start: 0, end: 60));
        collector.Add(Record(1, block: 2, start: 0, end: 61));

        //Assert
        await Assert.That(collector.Valid.Count).IsEqualTo(1);
        await Assert.That(collector.InvalidRecords.Items.Single().Errors.Single()).IsEqualTo(ImportErrorCodes.NotInPast);
    }

    [Test]
    [NotInParallel]
    [Timeout(30_000)]
    public async Task Select_DoesNotGoThroughPairs_WhenEverythingOverlaps(CancellationToken cancellationToken)
    {
        //Arrange: 20 billion pairs would not fit into the timeout. The test runs alone, so that others do not use it up.
        ImportRecord[] records = Enumerable.Range(0, LargeCount).Select(
            i => Record(i, block: i + 1, start: 0, end: 60, telescope: 1 + (i % 2), instrument: 1 + (i % 2))
        ).ToArray();

        //Act
        ArchiveImportResult result = await ImportAsync(records, ImportPolicy.MaximizeKept, archive: []);

        //Assert
        await Assert.That(result.Kept.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Select_AgreesWithExhaustiveSearch()
    {
        //Arrange: a valid archive is what an import into an empty one keeps.
        Gen<(ImportRecord[], ImportRecord[])> inputs = Gen.Select(Files, Files);

        //Act //Assert
        await inputs.SampleAsync(async input =>
        {
            (ImportRecord[] earlier, ImportRecord[] records) = input;
            List<ArchivedAssignment> archive = Archive(await ImportAsync(earlier, ImportPolicy.MaximizeKept, archive: []));
            ImportedAssignment[] file = ValidOf(records);
            ArchiveImportResult most = await ImportAsync(records, ImportPolicy.MaximizeKept, archive);
            ArchiveImportResult free = await ImportAsync(records, ImportPolicy.SkipConflicting, archive);
            ArchiveImportResult all = await ImportAsync(records, ImportPolicy.RejectAll, archive);
            string expectedFree = string.Join(' ', NaiveArchiveImport.WithoutConflicts(file, archive).Select(a => a.Index));
            int newCount = file.Count(a => !NaiveArchiveImport.IsArchived(a, archive));
            bool hasConflicts = free.Kept.Count < newCount;
            return IsValid(archive, most)
                && most.Kept.Count == NaiveArchiveImport.CountMostKept(file, archive)
                && most.ArchiveConflicts.Total == file.Count(a => NaiveArchiveImport.IsArchiveConflict(a, archive))
                && Describe(free) == expectedFree
                && all.IsRejected == hasConflicts
                && all.Kept.Count == (hasConflicts ? 0 : newCount);
        }, iter: 3_000);

        static bool IsValid(List<ArchivedAssignment> archive, ArchiveImportResult result)
        {
            ImportedAssignment[] kept = result.Kept.ToArray();
            return NaiveArchiveImport.WithoutConflicts(kept, archive).Count == kept.Length;
        }
    }

    [Test]
    [Arguments(ImportPolicy.RejectAll)]
    [Arguments(ImportPolicy.SkipConflicting)]
    [Arguments(ImportPolicy.MaximizeKept)]
    public async Task Select_FindsKeptRecordsInArchive_WhenFileIsImportedAgain(ImportPolicy policy)
    {
        //Act //Assert
        await Files.SampleAsync(async records =>
        {
            ArchiveImportResult first = await ImportAsync(records, policy, archive: []);
            int kept = first.Kept.Count;
            List<ArchivedAssignment> archive = Archive(first);
            ArchiveImportResult second = await ImportAsync(records, policy, archive);
            HashSet<int> archivedBlocks = archive.Select(a => a.ObservationBlockId).ToHashSet();
            return second.AlreadyArchivedCount == kept && !second.Kept.Any(a => archivedBlocks.Contains(a.BlockId));
        }, iter: 2_000);
    }

    [Test]
    public async Task Select_LimitsLists_ButNotTotals()
    {
        //Act
        ArchiveImportResult result = await ImportAsync(
            records: SpecificationExample(),
            policy: ImportPolicy.SkipConflicting,
            archive: [Archived(9, start: 0, end: 200)],
            limit: 1
        );

        //Assert
        await Assert.That((result.ArchiveConflicts.Total, result.ArchiveConflicts.Items.Count)).IsEqualTo((5L, 1));
        await Assert.That((result.Report.TelescopeOverlaps.Total, result.Report.TelescopeOverlaps.Items.Count)).IsEqualTo((5L, 1));
    }
    #endregion
}