using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Tests.Fakes;

namespace NightPlanner.Domain.Tests.ObservationBlocks;

/// <remarks>Spec section 2.1: every transition not listed there must be rejected by the domain model.</remarks>
public sealed class ObservationBlockLifecycleTests
{
    #region Static
    private static readonly ObservationBlockStatus[] ReachableStatuses =
    [
        ObservationBlockStatus.Pending,
        ObservationBlockStatus.Scheduled,
        ObservationBlockStatus.InProgress,
        ObservationBlockStatus.Completed,
        ObservationBlockStatus.Withdrawn,
        ObservationBlockStatus.Cancelled,
        ObservationBlockStatus.Abandoned,
    ];

    private static bool IsAllowed(LifecycleAction action, ObservationBlockStatus status)
    {
        return action switch
        {
            LifecycleAction.Schedule => status == ObservationBlockStatus.Pending,
            LifecycleAction.ReturnToPending => status == ObservationBlockStatus.Scheduled,
            LifecycleAction.Start => status == ObservationBlockStatus.Scheduled,
            LifecycleAction.Complete => status == ObservationBlockStatus.InProgress,
            LifecycleAction.Fail => status == ObservationBlockStatus.InProgress,
            LifecycleAction.Withdraw => status is ObservationBlockStatus.Pending or ObservationBlockStatus.Scheduled,
            LifecycleAction.Cancel => status is ObservationBlockStatus.Pending or ObservationBlockStatus.Scheduled,
            _ => false,
        };
    }

    public static IEnumerable<(ObservationBlockStatus, LifecycleAction)> InvalidTransitions()
    {
        foreach(ObservationBlockStatus status in ReachableStatuses)
        {
            foreach(LifecycleAction action in Enum.GetValues<LifecycleAction>())
            {
                if(!IsAllowed(action, status))
                {
                    yield return (status, action);
                }
            }
        }
    }
    #endregion

    #region Instance
    [Test]
    public async Task Schedule_ReservesProgramQuota()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.Create();

        //Act
        block.Schedule(program);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(program.ReservedMinutes).IsEqualTo(ObservationBlockFactory.DurationMinutes);
    }

    [Test]
    public async Task Schedule_KeepsBlockPending_WhenQuotaIsExceeded()
    {
        //Arrange
        ScienceProgram program = new("Tiny", ProgramCategory.C, "pi-1", allocatedMinutes: 30);
        ObservationBlock block = ObservationBlockFactory.Create();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.Schedule(program);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.QuotaExceeded);
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Conflict);
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    [Arguments(ReturnReason.Preempted)]
    [Arguments(ReturnReason.Weather)]
    [Arguments(ReturnReason.Maintenance)]
    [Arguments(ReturnReason.Removed)]
    public async Task ReturnToPending_ReleasesQuotaAndKeepsReason(ReturnReason reason)
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);

        //Act
        block.ReturnToPending(program, reason);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(block.LastReturnReason).IsEqualTo(reason);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task ReturnToPending_Throws_WhenReasonIsFailure()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReturnToPending(program, ReturnReason.Failed);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObReturnReasonInvalid);
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
    }

    [Test]
    public async Task Start_MovesBlockInProgress()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, program);

        //Act
        block.Start(ObservationBlockFactory.NightTime);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.InProgress);
        await Assert.That(block.StartedAt).IsEqualTo(ObservationBlockFactory.NightTime);
    }

    [Test]
    public async Task Complete_MovesMinutesFromReservedToUsed()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.InProgress, program);
        DateTimeOffset completedAt = ObservationBlockFactory.NightTime.AddMinutes(ObservationBlockFactory.DurationMinutes);

        //Act
        block.Complete(program, completedAt);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Completed);
        await Assert.That(block.CompletedAt).IsEqualTo(completedAt);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
        await Assert.That(program.UsedMinutes).IsEqualTo(ObservationBlockFactory.DurationMinutes);
    }

    [Test]
    public async Task Complete_Throws_WhenCompletedBeforeStart()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.InProgress, program);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.Complete(program, ObservationBlockFactory.NightTime.AddMinutes(-1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObCompletedBeforeStart);
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.InProgress);
        await Assert.That(program.UsedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Fail_ReturnsBlockToPendingWithoutChargingQuota()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.InProgress, program);

        //Act
        block.Fail(program);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(block.FailedAttempts).IsEqualTo(1);
        await Assert.That(block.LastReturnReason).IsEqualTo(ReturnReason.Failed);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
        await Assert.That(program.UsedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Fail_AbandonsBlock_WhenThirdAttemptFails()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.Create();
        for(int attempt = 1; attempt < ObservationBlock.MaxFailedAttempts; attempt++)
        {
            block.Schedule(program);
            block.Start(ObservationBlockFactory.NightTime);
            block.Fail(program);
        }
        block.Schedule(program);
        block.Start(ObservationBlockFactory.NightTime);

        //Act
        block.Fail(program);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Abandoned);
        await Assert.That(block.FailedAttempts).IsEqualTo(ObservationBlock.MaxFailedAttempts);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    [Arguments(ObservationBlockStatus.Pending)]
    [Arguments(ObservationBlockStatus.Scheduled)]
    public async Task Withdraw_ReleasesReservedQuota(ObservationBlockStatus status)
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(status, program);

        //Act
        block.Withdraw(program);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Withdrawn);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    [Arguments(ObservationBlockStatus.Pending)]
    [Arguments(ObservationBlockStatus.Scheduled)]
    public async Task Cancel_ReleasesReservedQuota(ObservationBlockStatus status)
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(status, program);

        //Act
        block.Cancel(program);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    [MethodDataSource(nameof(InvalidTransitions))]
    public async Task Transition_Throws_WhenNotAllowedFromStatus(ObservationBlockStatus status, LifecycleAction action)
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(status, program);
        int reservedBefore = program.ReservedMinutes;
        int usedBefore = program.UsedMinutes;

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            ObservationBlockFactory.Apply(block, action, program);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObInvalidTransition);
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Conflict);
        await Assert.That(block.Status).IsEqualTo(status);
        await Assert.That(program.ReservedMinutes).IsEqualTo(reservedBefore);
        await Assert.That(program.UsedMinutes).IsEqualTo(usedBefore);
    }

    [Test]
    public async Task Schedule_Throws_WhenProgramIsNotTheBlocksProgram()
    {
        //Arrange
        ScienceProgram otherProgram = EntityId.Assign(ObservationBlockFactory.CreateProgram(), 99);
        ObservationBlock block = ObservationBlockFactory.Create();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.Schedule(otherProgram);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObProgramMismatch);
        await Assert.That(otherProgram.ReservedMinutes).IsEqualTo(0);
    }
    #endregion
}