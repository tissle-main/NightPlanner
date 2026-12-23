using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.Tests.ObservationBlocks;

public sealed class WithdrawalCascadeTests
{
    [Test]
    public async Task Apply_CancelsOnlyBlocksThatHaveNotStarted_AndReleasesTheirReserve()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock withdrawn = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);
        ObservationBlock scheduled = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);
        ObservationBlock pending = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Pending, program);
        ObservationBlock started = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.InProgress, program);
        ObservationBlock completed = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Completed, program);
        ObservationBlock cancelled = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Cancelled, program);

        //Act
        Withdrawal withdrawal = WithdrawalCascade.Apply(withdrawn, [scheduled, pending, started, completed, cancelled], program);

        //Assert
        await Assert.That(withdrawn.Status).IsEqualTo(ObservationBlockStatus.Withdrawn);
        await Assert.That(withdrawal.Cancelled.SequenceEqual([scheduled, pending])).IsTrue();
        await Assert.That(scheduled.Status).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(pending.Status).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(started.Status).IsEqualTo(ObservationBlockStatus.InProgress);
        await Assert.That(completed.Status).IsEqualTo(ObservationBlockStatus.Completed);
        await Assert.That(withdrawal.ReleasedMinutes).IsEqualTo(2 * ObservationBlockFactory.DurationMinutes);
        await Assert.That(program.ReservedMinutes).IsEqualTo(ObservationBlockFactory.DurationMinutes);
        await Assert.That(program.UsedMinutes).IsEqualTo(ObservationBlockFactory.DurationMinutes);
    }

    [Test]
    public async Task Apply_ReleasesNothing_WhenNoBlockIsScheduled()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock withdrawn = ObservationBlockFactory.Create();
        ObservationBlock dependent = ObservationBlockFactory.Create();

        //Act
        Withdrawal withdrawal = WithdrawalCascade.Apply(withdrawn, [dependent], program);

        //Assert
        await Assert.That(withdrawal.Cancelled.Count).IsEqualTo(1);
        await Assert.That(withdrawal.ReleasedMinutes).IsEqualTo(0);
    }

    [Test]
    [Arguments(ObservationBlockStatus.InProgress)]
    [Arguments(ObservationBlockStatus.Completed)]
    [Arguments(ObservationBlockStatus.Withdrawn)]
    public async Task Apply_ThrowsAndKeepsDependents_WhenBlockCannotBeWithdrawn(ObservationBlockStatus status)
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(status, program);
        ObservationBlock dependent = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);

        //Act
        DomainException? exception = await Assert.That(() => WithdrawalCascade.Apply(block, [dependent], program)).Throws<DomainException>();

        //Assert
        await Assert.That(exception!.Code).IsEqualTo(ErrorCodes.ObInvalidTransition);
        await Assert.That(dependent.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
    }
}