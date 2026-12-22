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
    public async Task Move_KeepsAssignmentAndChangesPlace()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);
        Assignment assignment = plan.Assign(observationBlockId: 7, telescopeId: 1, instrumentId: 1, Evening, Evening.AddHours(1));

        //Act
        plan.Move(observationBlockId: 7, telescopeId: 2, instrumentId: 3, Evening.AddHours(2), Evening.AddHours(3));
        Assignment stored = plan.Assignments.Single();

        //Assert
        await Assert.That(stored).IsSameReferenceAs(assignment);
        await Assert.That(assignment.TelescopeId).IsEqualTo(2);
        await Assert.That(assignment.InstrumentId).IsEqualTo(3);
        await Assert.That(assignment.Start).IsEqualTo(Evening.AddHours(2));
        await Assert.That(assignment.End).IsEqualTo(Evening.AddHours(3));
    }

    [Test]
    public async Task Move_Throws_WhenBlockIsNotAssigned()
    {
        //Arrange
        NightPlan plan = new(nightId: 1, CreatedAt);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            plan.Move(observationBlockId: 7, telescopeId: 1, instrumentId: 1, Evening, Evening.AddHours(1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.PlanAssignmentNotFound);
    }

    [Test]
    public async Task RequirePublished_Throws_ForDraftAndClosedPlan()
    {
        //Arrange
        NightPlan draft = new(nightId: 1, CreatedAt);
        NightPlan closed = new(nightId: 1, CreatedAt);
        closed.Publish(CreatedAt);
        closed.Close(CreatedAt);

        //Act
        DomainException draftException = Assert.Throws<DomainException>(draft.RequirePublished);
        DomainException closedException = Assert.Throws<DomainException>(closed.RequirePublished);

        //Assert
        await Assert.That(draftException.Code).IsEqualTo(ErrorCodes.PlanInvalidTransition);
        await Assert.That(closedException.Code).IsEqualTo(ErrorCodes.PlanClosed);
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