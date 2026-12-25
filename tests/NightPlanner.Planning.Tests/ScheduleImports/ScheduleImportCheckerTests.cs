using NightPlanner.Domain.Common;
using NightPlanner.Planning.ScheduleImports;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.ScheduleImports;

public sealed class ScheduleImportCheckerTests
{
    #region Static
    private const int Limit = 1000;
    private const int Unknown = 99;

    private static readonly ImportReferences Known = new(
        BlockIds: new HashSet<int>
        {
            1,
            2,
            3,
        },
        TelescopeIds: new HashSet<int>
        {
            1,
            2,
        },
        InstrumentIds: new HashSet<int>
        {
            1,
            2,
        }
    );

    private static ImportRecord Record(int index, int blockId = 1, int startsAt = 0)
    {
        return new ImportRecord(index, blockId, TelescopeId: 1, InstrumentId: 1, Nights.At(startsAt), Nights.At(startsAt + 60));
    }
    private static string Describe(ImportReport report)
    {
        return string.Join(' ', report.InvalidRecords.Items.Select(r => $"{r.Index}:{string.Join('+', r.Errors)}"));
    }
    #endregion

    #region Instance
    [Test]
    public async Task Check_ListsInvalidRecords_AndChecksTheRest()
    {
        //Arrange
        ImportRecord[] records =
        [
            Record(0, blockId: 1),
            Record(1) with { End = Nights.At(0) },
            Record(2) with { End = Nights.At(-1) },
            Record(3) with { BlockId = Unknown, TelescopeId = Unknown, InstrumentId = Unknown },
            Record(4) with { Start = null },
            Record(5) with { Start = Nights.At(0).AddSeconds(1) },
            Record(6) with { Start = Nights.At(0).ToOffset(TimeSpan.FromHours(2)) },
            Record(7, blockId: 2, startsAt: 30),
        ];
        string[] expected =
        [
            $"1:{ErrorCodes.IntervalEmpty}",
            $"2:{ErrorCodes.IntervalEmpty}",
            $"3:{ImportErrorCodes.BlockUnknown}+{ImportErrorCodes.TelescopeUnknown}+{ImportErrorCodes.InstrumentUnknown}",
            $"4:{ImportErrorCodes.FieldMissing}",
            $"5:{ErrorCodes.TimeNotWholeMinute}",
            $"6:{ErrorCodes.TimeNotUtc}",
        ];

        //Act
        ImportReport report = ScheduleImportChecker.Check(records, Known, Limit);

        //Assert
        await Assert.That(Describe(report)).IsEqualTo(string.Join(' ', expected));
        await Assert.That(report.InvalidRecords.Total).IsEqualTo(6);
        await Assert.That(report.RecordCount).IsEqualTo(8);
        await Assert.That(report.ValidCount).IsEqualTo(2);
        await Assert.That(report.TelescopeOverlaps.Total).IsEqualTo(1);
        await Assert.That(report.Duplicates.Total).IsEqualTo(0);
    }

    [Test]
    [Arguments(long.MaxValue)]
    [Arguments((1L << 32) + 1)]
    [Arguments(-1L)]
    public async Task Check_TreatsIdentifierOutOfRangeAsUnknown(long id)
    {
        //Arrange: cut to 32 bits, the second identifier would become the existing block 1.
        ImportRecord record = Record(0) with { BlockId = id };

        //Act
        ImportReport report = ScheduleImportChecker.Check([record], Known, Limit);

        //Assert
        await Assert.That(Describe(report)).IsEqualTo($"0:{ImportErrorCodes.BlockUnknown}");
        await Assert.That(report.InvalidRecords.Items.Single().BlockId).IsEqualTo(id);
    }

    [Test]
    public async Task Check_ListsDuplicatesByBlock()
    {
        //Arrange
        ImportRecord[] records =
        [
            Record(0, blockId: 3),
            Record(1, blockId: 1, startsAt: 60),
            Record(2, blockId: 3, startsAt: 120),
            Record(3, blockId: 2, startsAt: 180),
            Record(4, blockId: 1, startsAt: 240),
            Record(5, blockId: 3, startsAt: 300),
        ];

        //Act
        ImportReport report = ScheduleImportChecker.Check(records, Known, Limit);
        IEnumerable<string> duplicates = report.Duplicates.Items.Select(d => $"{d.BlockId}:{string.Join(',', d.Records)}");

        //Assert
        await Assert.That(string.Join(' ', duplicates)).IsEqualTo("1:1,4 3:0,2,5");
        await Assert.That(report.TelescopeOverlaps.Total).IsEqualTo(0);
    }

    [Test]
    public async Task Check_CountsAllCopiesOfBlock_ButListsFirst()
    {
        //Arrange
        int count = ScheduleImportChecker.MaxRecordsPerDuplicate + 1;
        ImportRecord[] records = Enumerable.Range(0, count).Select(i => Record(i, startsAt: 60 * i)).ToArray();

        //Act
        DuplicateBlock duplicate = ScheduleImportChecker.Check(records, Known, Limit).Duplicates.Items.Single();

        //Assert
        await Assert.That(duplicate.RecordCount).IsEqualTo(count);
        await Assert.That(duplicate.Records.SequenceEqual(Enumerable.Range(0, count - 1))).IsTrue();
    }

    [Test]
    public async Task Check_LimitsEveryList_ButNotTotals()
    {
        //Arrange
        ImportRecord[] records =
        [
            Record(0, blockId: 1),
            Record(1, blockId: 1),
            Record(2, blockId: 2),
            Record(3, blockId: 2) with { TelescopeId = 2 },
            Record(4, blockId: Unknown),
            Record(5, blockId: Unknown),
        ];

        //Act
        ImportReport report = ScheduleImportChecker.Check(records, Known, limit: 1);

        //Assert
        await Assert.That((report.TelescopeOverlaps.Total, report.TelescopeOverlaps.Items.Count)).IsEqualTo((3L, 1));
        await Assert.That((report.InstrumentOverlaps.Total, report.InstrumentOverlaps.Items.Count)).IsEqualTo((3L, 1));
        await Assert.That((report.Duplicates.Total, report.Duplicates.Items.Count)).IsEqualTo((2L, 1));
        await Assert.That((report.InvalidRecords.Total, report.InvalidRecords.Items.Count)).IsEqualTo((2L, 1));
    }

    [Test]
    public async Task Check_ReturnsEmptyReport_ForEmptyImport()
    {
        //Act
        ImportReport report = ScheduleImportChecker.Check([], Known, Limit);

        //Assert
        await Assert.That((report.RecordCount, report.ValidCount)).IsEqualTo((0, 0));
        await Assert.That(report.TelescopeOverlaps.Total + report.InstrumentOverlaps.Total + report.Duplicates.Total).IsEqualTo(0);
    }
    #endregion
}