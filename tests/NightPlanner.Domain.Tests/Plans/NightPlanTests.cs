using NightPlanner.Domain.Common;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Domain.Tests.Plans;

public sealed class NightPlanTests
{
    #region Static
    private static readonly DateTimeOffset CreatedAt = new(2026, 3, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Evening = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);
    #endregion

    #region Instance
    [Test]
    public async Task Publish_MovesDraftToPublished()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);

        //Act
        plan.Publish(CreatedAt.AddHours(1));

        //Assert
        await Assert.That(plan.Status).IsEqualTo(NightPlanStatus.Published);
        await Assert.That(plan.PublishedAt).IsEqualTo(CreatedAt.AddHours(1));
    }

    [Test]
    public async Task Publish_Throws_WhenPlanIsAlreadyPublished()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);
        plan.Publish(CreatedAt);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.Publish(CreatedAt);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanInvalidTransition);
    }

    [Test]
    public async Task Close_Throws_WhenPlanIsDraft()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.Close(CreatedAt);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanInvalidTransition);
    }

    [Test]
    public async Task Assign_Throws_WhenBlockIsAlreadyAssigned()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);
        plan.Assign(observationBlockId: 5, telescopeId: 1, instrumentId: 1, Evening, Evening.AddHours(1));

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.Assign(observationBlockId: 5, telescopeId: 2, instrumentId: 2, Evening.AddHours(2), Evening.AddHours(3));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanObAlreadyAssigned);
        await Assert.That(plan.Assignments).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Assign_Throws_WhenPlanIsClosed()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);
        plan.Publish(CreatedAt);
        plan.Close(CreatedAt.AddDays(1));

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.Assign(observationBlockId: 5, telescopeId: 1, instrumentId: 1, Evening, Evening.AddHours(1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanClosed);
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Conflict);
    }

    [Test]
    public async Task Unassign_RemovesAssignmentOfBlock()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);
        plan.Assign(observationBlockId: 5, telescopeId: 1, instrumentId: 1, Evening, Evening.AddHours(1));
        plan.Publish(CreatedAt);

        //Act
        plan.Unassign(5);

        //Assert
        await Assert.That(plan.HasAssignmentFor(5)).IsFalse();
    }
    #endregion
}