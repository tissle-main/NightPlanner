using System.Globalization;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Domain.Tests.Plans;

public sealed class PlanDiffTests
{
    #region Static
    private const int A = 1;
    private const int B = 2;
    private const int C = 3;

    private static readonly DateTimeOffset Dusk = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);

    private static PlanVersionAssignment Place(int block, int start, int duration = 60, int telescope = 1, int instrument = 1)
    {
        return new PlanVersionAssignment(block, telescope, instrument, Dusk.AddMinutes(start), Dusk.AddMinutes(start + duration));
    }
    private static string Describe(PlanDiff diff)
    {
        string added = string.Join(',', diff.Added.Select(a => a.ObservationBlockId));
        string removed = string.Join(',', diff.Removed.Select(a => a.ObservationBlockId));
        string moved = string.Join(',', diff.Moved.Select(
            m => string.Create(CultureInfo.InvariantCulture, $"{m.To.ObservationBlockId}@{m.From.Start:HH:mm}>{m.To.Start:HH:mm}")
        ));
        return $"+{added} -{removed} ~{moved} ={diff.Unchanged}";
    }
    #endregion

    #region Instance
    [Test]
    public async Task Between_FindsChanges_ForSpecificationExample()
    {
        //Arrange
        PlanVersionAssignment[] first = [Place(A, 0), Place(B, 60, duration: 40)];
        PlanVersionAssignment[] second = [Place(A, 0), Place(B, 90, duration: 40), Place(C, 150, duration: 30)];

        //Act
        string forward = Describe(PlanDiff.Between(first, second));
        string backward = Describe(PlanDiff.Between(second, first));

        //Assert
        await Assert.That(forward).IsEqualTo("+3 - ~2@23:00>23:30 =1");
        await Assert.That(backward).IsEqualTo("+ -3 ~2@23:30>23:00 =1");
    }

    [Test]
    [Arguments(2, 1)]
    [Arguments(1, 2)]
    public async Task Between_ReportsMove_WhenOnlyTelescopeOrInstrumentChanges(int telescope, int instrument)
    {
        //Act
        PlanDiff diff = PlanDiff.Between([Place(A, 0)], [Place(A, 0, telescope: telescope, instrument: instrument)]);

        //Assert
        await Assert.That(diff.Moved.Count).IsEqualTo(1);
        await Assert.That(diff.IsEmpty).IsFalse();
    }

    [Test]
    public async Task Between_HandlesEmptyPlans()
    {
        //Act
        PlanDiff nothing = PlanDiff.Between([], []);
        string everythingAdded = Describe(PlanDiff.Between([], [Place(A, 0), Place(B, 60)]));
        string everythingRemoved = Describe(PlanDiff.Between([Place(A, 0), Place(B, 60)], []));

        //Assert
        await Assert.That(nothing.IsEmpty).IsTrue();
        await Assert.That(everythingAdded).IsEqualTo("+1,2 - ~ =0");
        await Assert.That(everythingRemoved).IsEqualTo("+ -1,2 ~ =0");
    }
    #endregion
}