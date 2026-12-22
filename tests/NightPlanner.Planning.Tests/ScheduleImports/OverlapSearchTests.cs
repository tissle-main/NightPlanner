using CsCheck;
using NightPlanner.Planning.ScheduleImports;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.ScheduleImports;

public sealed class OverlapSearchTests
{
    #region Static
    private const int LargeCount = 200_000;
    private const int Limit = 1000;
    private const int NoLimit = int.MaxValue;

    private static readonly Gen<(int, int, int, int)[]> Rows = Gen.Select(Gen.Int[1, 3], Gen.Int[1, 3], Gen.Int[0, 30], Gen.Int[1, 12]).Array[0, 40];
    private static readonly Gen<ImportedAssignment[]> Schedules = Rows.Select(rows =>
    {
        return rows.Select(
            selector: static ImportedAssignment((int, int, int, int) row, int index) =>
            {
                (int telescope, int instrument, int start, int duration) = row;
                return At(index, telescope, instrument, start, start + duration);
            }
        ).ToArray();
    });

    private static ImportedAssignment At(int index, int telescope, int instrument, int start, int end)
    {
        return new ImportedAssignment(index, BlockId: index + 1, telescope, instrument, Nights.At(start), Nights.At(end));
    }
    private static string Describe(Excerpt<Overlap> overlaps)
    {
        IEnumerable<string> pairs = overlaps.Items.Select(o => $"{o.First.BlockId}-{o.Second.BlockId}");
        return $"{overlaps.Total}: {string.Join(' ', pairs)}".TrimEnd();
    }
    private static string DescribeUnordered(IEnumerable<(int First, int Second)> pairs)
    {
        return string.Join(' ', pairs.Select(p => (Math.Min(p.First, p.Second), Math.Max(p.First, p.Second))).Order());
    }
    #endregion

    #region Instance
    [Test]
    public async Task OnTelescopes_FindsPairs_ForSpecificationExample()
    {
        //Arrange: A 22:00-23:00, B 22:30-23:30, C 23:00-23:45, D 23:45-00:30, E 22:15-22:20 as blocks 1 to 5.
        ImportedAssignment[] schedule =
        [
            At(0, telescope: 1, instrument: 1, start: 0, end: 60),
            At(1, telescope: 1, instrument: 1, start: 30, end: 90),
            At(2, telescope: 1, instrument: 1, start: 60, end: 105),
            At(3, telescope: 1, instrument: 1, start: 105, end: 150),
            At(4, telescope: 1, instrument: 1, start: 15, end: 20),
        ];

        //Act
        string overlaps = Describe(OverlapSearch.OnTelescopes(schedule, NoLimit));

        //Assert
        await Assert.That(overlaps).IsEqualTo("3: 1-5 1-2 2-3");
    }

    [Test]
    [Arguments(60, 120, "0:")]
    [Arguments(59, 120, "1: 1-2")]
    [Arguments(0, 60, "1: 1-2")]
    [Arguments(20, 40, "1: 1-2")]
    [Arguments(0, 61, "1: 1-2")]
    public async Task OnTelescopes_TreatsIntervalsAsHalfOpen(int start, int end, string expected)
    {
        //Arrange
        ImportedAssignment[] schedule =
        [
            At(0, telescope: 1, instrument: 1, start: 0, end: 60),
            At(1, telescope: 1, instrument: 1, start: start, end: end),
        ];

        //Act
        string overlaps = Describe(OverlapSearch.OnTelescopes(schedule, NoLimit));

        //Assert
        await Assert.That(overlaps).IsEqualTo(expected);
    }

    [Test]
    public async Task Search_SeparatesTelescopesAndInstruments()
    {
        //Arrange: 1 and 2 share a telescope, 1 and 3 an instrument, 4 shares nothing.
        ImportedAssignment[] schedule =
        [
            At(0, telescope: 1, instrument: 1, start: 0, end: 60),
            At(1, telescope: 1, instrument: 2, start: 0, end: 60),
            At(2, telescope: 2, instrument: 1, start: 0, end: 60),
            At(3, telescope: 3, instrument: 3, start: 0, end: 60),
        ];

        //Act
        string onTelescopes = Describe(OverlapSearch.OnTelescopes(schedule, NoLimit));
        string ofInstruments = Describe(OverlapSearch.OfInstruments(schedule, NoLimit));

        //Assert
        await Assert.That(onTelescopes).IsEqualTo("1: 1-2");
        await Assert.That(ofInstruments).IsEqualTo("1: 1-3");
    }

    [Test]
    public async Task Search_FindsNothing_InEmptySchedule()
    {
        //Act
        string onTelescopes = Describe(OverlapSearch.OnTelescopes([], Limit));
        string ofInstruments = Describe(OverlapSearch.OfInstruments([], Limit));

        //Assert
        await Assert.That(onTelescopes).IsEqualTo("0:");
        await Assert.That(ofInstruments).IsEqualTo("0:");
    }

    [Test]
    [Timeout(30_000)]
    public async Task Search_CountsWithoutListing_WhenEverythingOverlapsOnOneTelescope(CancellationToken cancellationToken)
    {
        //Arrange: going through the pairs, 20 billion of them, would not fit into the timeout.
        ImportedAssignment[] schedule = Enumerable.Range(0, LargeCount).Select(i => At(i, telescope: 1, instrument: 1, start: 0, end: 60)).ToArray();

        //Act
        Excerpt<Overlap> onTelescopes = OverlapSearch.OnTelescopes(schedule, Limit);
        Excerpt<Overlap> ofInstruments = OverlapSearch.OfInstruments(schedule, Limit);

        //Assert
        await Assert.That(onTelescopes.Total).IsEqualTo(LargeCount * (LargeCount - 1L) / 2);
        await Assert.That(onTelescopes.Items.Count).IsEqualTo(Limit);
        await Assert.That(ofInstruments.Total).IsEqualTo(0);
    }

    [Test]
    [Timeout(30_000)]
    public async Task OfInstruments_CountsWithoutListing_WhenEverythingOverlapsAcrossTelescopes(CancellationToken cancellationToken)
    {
        //Arrange
        IEnumerable<int> indexes = Enumerable.Range(0, LargeCount);
        ImportedAssignment[] schedule = indexes.Select(i => At(i, telescope: 1 + (i % 2), instrument: 1, start: 0, end: 60)).ToArray();

        //Act
        Excerpt<Overlap> overlaps = OverlapSearch.OfInstruments(schedule, Limit);

        //Assert
        await Assert.That(overlaps.Total).IsEqualTo(LargeCount / 2L * (LargeCount / 2L));
        await Assert.That(overlaps.Items.Count).IsEqualTo(Limit);
    }

    [Test]
    public void Search_AgreesWithComparisonOfAllPairs()
    {
        //Act //Assert
        Gen<(ImportedAssignment[], int)> inputs = Gen.Select(Schedules, Gen.Int[0, 50]);
        inputs.Sample(
            predicate: static bool(ImportedAssignment[] schedule, int limit) =>
            {
                string onTelescopes = Describe(OverlapSearch.OnTelescopes(schedule, limit));
                string naiveOnTelescopes = Describe(NaiveOverlapSearch.OnTelescopes(schedule, limit));
                string ofInstruments = Describe(OverlapSearch.OfInstruments(schedule, limit));
                string naiveOfInstruments = Describe(NaiveOverlapSearch.OfInstruments(schedule, limit));
                return onTelescopes == naiveOnTelescopes && ofInstruments == naiveOfInstruments;
            },
            iter: 10_000
        );
    }

    [Test]
    public void Search_AgreesWithPlanningRules()
    {
        //Act //Assert
        Schedules.Sample(schedule =>
        {
            PlannedAssignment[] assignments = schedule.Select(
                a => Nights.Assignment(
                    block: Nights.Block(a.BlockId),
                    start: (int)(a.Start - Nights.Dusk).TotalMinutes,
                    slot: new InstrumentSlot(a.TelescopeId, a.InstrumentId),
                    duration: (int)(a.End - a.Start).TotalMinutes
                )
            ).ToArray();
            PlanningSnapshot snapshot = Nights.Snapshot(assignments.Select(a => a.Block).ToArray());
            IReadOnlyList<RuleViolation> violations = RuleSet.Standard.Check(Nights.Plan(snapshot, assignments));
            return IsSame("I6", OverlapSearch.OnTelescopes(schedule, NoLimit)) && IsSame("I11", OverlapSearch.OfInstruments(schedule, NoLimit));

            bool IsSame(string rule, Excerpt<Overlap> overlaps)
            {
                string expected = DescribeUnordered(violations.Where(v => v.Rule == rule).Select(v => (v.BlockId, v.ConflictsWith!.Value)));
                return DescribeUnordered(overlaps.Items.Select(o => (o.First.BlockId, o.Second.BlockId))) == expected;
            }
        }, iter: 2_000);
    }

    [Test]
    public void Search_DoesNotDependOnInputOrder()
    {
        //Arrange
        Gen<(ImportedAssignment[] Schedule, ImportedAssignment[] Shuffled)> inputs = Schedules.SelectMany(
            s => Gen.Shuffle(s).Select(shuffled => (s, shuffled))
        );

        //Act //Assert
        inputs.Sample(input =>
        {
            string onTelescopes = Describe(OverlapSearch.OnTelescopes(input.Schedule, limit: 10));
            string shuffledOnTelescopes = Describe(OverlapSearch.OnTelescopes(input.Shuffled, limit: 10));
            string ofInstruments = Describe(OverlapSearch.OfInstruments(input.Schedule, limit: 10));
            string shuffledOfInstruments = Describe(OverlapSearch.OfInstruments(input.Shuffled, limit: 10));
            return onTelescopes == shuffledOnTelescopes && ofInstruments == shuffledOfInstruments;
        }, iter: 2_000);
    }
    #endregion
}