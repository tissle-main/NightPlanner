using NightPlanner.Domain.Common;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Domain.Tests.Plans;

public sealed class PlanVersionTests
{
    #region Static
    private static readonly DateTimeOffset CreatedAt = new(2026, 3, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Evening = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);

    private static NightPlan PlanWith(params int[] blocks)
    {
        NightPlan plan = new(nightId: 1, CreatedAt);
        for(int i = 0; i < blocks.Length; i++)
        {
            plan.Assign(blocks[i], telescopeId: 1, instrumentId: 1, Evening.AddHours(i), Evening.AddHours(i + 1));
        }
        return plan;
    }
    private static string Describe(IEnumerable<PlanVersionAssignment> assignments)
    {
        return string.Join(' ', assignments.Select(a => $"{a.ObservationBlockId}@{(a.Start - Evening).TotalMinutes}"));
    }
    #endregion

    #region Instance
    [Test]
    public async Task Publish_CreatesFirstVersion()
    {
        //Arrange
        NightPlan plan = PlanWith(5, 6);

        //Act
        PlanVersion version = plan.Publish(CreatedAt, "planner");
        string assignments = Describe(version.Assignments);

        //Assert
        await Assert.That((version.Number, version.Cause, version.AuthorId)).IsEqualTo((1, PlanVersionCause.Publication, "planner"));
        await Assert.That(assignments).IsEqualTo("5@0 6@60");
    }

    [Test]
    public async Task RecordChange_LeavesEarlierVersionsUnchanged()
    {
        //Arrange
        NightPlan plan = PlanWith(5);
        PlanVersion first = plan.Publish(CreatedAt);
        IReadOnlyList<PlanVersionAssignment> before = plan.CopyAssignments();

        //Act
        plan.Move(5, telescopeId: 1, instrumentId: 1, Evening.AddMinutes(30), Evening.AddMinutes(90));
        PlanVersion? second = plan.RecordChange(before, PlanVersionCause.Weather, authorId: null, CreatedAt);

        //Assert
        await Assert.That(second!.Number).IsEqualTo(2);
        await Assert.That(second.AuthorId).IsNull();
        await Assert.That(Describe(first.Assignments)).IsEqualTo("5@0");
        await Assert.That(Describe(second.Assignments)).IsEqualTo("5@30");
    }

    [Test]
    public async Task RecordChange_CreatesNoVersion_WhenNothingChanged()
    {
        //Arrange
        NightPlan plan = PlanWith(5);
        plan.Publish(CreatedAt);
        IReadOnlyList<PlanVersionAssignment> before = plan.CopyAssignments();

        //Act
        PlanVersion? unchanged = plan.RecordChange(before, PlanVersionCause.ManualChange, "planner", CreatedAt);
        PlanVersion rollback = plan.RecordRollback(restoredNumber: 1, "planner", CreatedAt);

        //Assert
        await Assert.That(unchanged).IsNull();
        await Assert.That((rollback.Number, rollback.RestoredNumber)).IsEqualTo((2, 1));
    }

    [Test]
    public async Task RecordRollback_Throws_WhenPlanIsDraft()
    {
        //Arrange
        NightPlan plan = PlanWith(5);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.RecordRollback(restoredNumber: 1, "planner", CreatedAt);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanInvalidTransition);
    }

    [Test]
    public async Task RestoreOver_KeepsFixedBlocksInPlace()
    {
        //Arrange: version 1 is 5, 6, 7. Now 5 is elsewhere, 6 is gone and 8 has come. Blocks 5 and 8 are being observed.
        NightPlan plan = PlanWith(5, 6, 7);
        PlanVersion version = plan.Publish(CreatedAt);
        plan.Move(5, telescopeId: 2, instrumentId: 2, Evening, Evening.AddHours(1));
        plan.Unassign(6);
        plan.Assign(8, telescopeId: 3, instrumentId: 3, Evening, Evening.AddHours(1));

        //Act
        PlanDiff withFixed = version.RestoreOver(plan.CopyAssignments(), new HashSet<int> { 5, 8 });
        PlanDiff withoutFixed = version.RestoreOver(plan.CopyAssignments(), new HashSet<int>());

        //Assert
        await Assert.That(Describe(withFixed.Added)).IsEqualTo("6@60");
        await Assert.That(withFixed.Removed.Count + withFixed.Moved.Count).IsEqualTo(0);
        await Assert.That(withFixed.Unchanged).IsEqualTo(3);
        await Assert.That(Describe(withoutFixed.Removed)).IsEqualTo("8@0");
        await Assert.That(withoutFixed.Moved.Single().To.TelescopeId).IsEqualTo(1);
    }
    #endregion
}