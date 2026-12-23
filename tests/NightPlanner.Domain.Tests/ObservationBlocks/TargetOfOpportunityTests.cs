using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Tests.Fakes;

namespace NightPlanner.Domain.Tests.ObservationBlocks;

public sealed class TargetOfOpportunityTests
{
    #region Static
    private static readonly DateTimeOffset WindowStart = ObservationBlockFactory.NightTime;

    private static ObservationBlock Create(int durationMinutes = 60, int windowMinutes = 170)
    {
        return ObservationBlock.CreateTargetOfOpportunity(
            targetId: 1,
            durationMinutes: durationMinutes,
            requiredCapabilities: ["imaging"],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            windowStart: WindowStart,
            deadline: WindowStart.AddMinutes(windowMinutes),
            submittedAt: ObservationBlockFactory.SubmittedAt
        );
    }
    private static async Task<string?> CodeOfAsync(Action action)
    {
        DomainException? exception = await Assert.That(action).Throws<DomainException>();
        return exception?.Code;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Create_KeepsWindowAsStartConstraint()
    {
        //Act
        ObservationBlock block = Create();

        //Assert
        await Assert.That(block.IsTargetOfOpportunity).IsTrue();
        await Assert.That(block.EarliestStart).IsEqualTo(WindowStart);
        await Assert.That(block.LatestStart).IsEqualTo(WindowStart.AddMinutes(110));
    }

    [Test]
    [Arguments(60, 60, null)]
    [Arguments(60, 59, ErrorCodes.TooWindowTooShort)]
    [Arguments(60, -10, ErrorCodes.TooWindowTooShort)]
    [Arguments(4, 60, ErrorCodes.ObDurationInvalid)]
    public async Task Create_RequiresWindowForWholeDuration(int durationMinutes, int windowMinutes, string? expectedCode)
    {
        //Act
        string? code = null;
        try
        {
            Create(durationMinutes, windowMinutes);
        }
        catch(DomainException exception)
        {
            code = exception.Code;
        }

        //Assert
        await Assert.That(code).IsEqualTo(expectedCode);
    }

    [Test]
    public async Task Lifecycle_NeedsNoProgram()
    {
        //Arrange
        ObservationBlock block = Create();

        //Act
        block.Schedule(program: null);
        block.Start(WindowStart);
        block.Complete(program: null, WindowStart.AddMinutes(60));

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Completed);
    }

    [Test]
    public async Task Schedule_RequiresOwnProgram_OnlyForOrdinaryBlock()
    {
        //Arrange
        ScienceProgram program = ObservationBlockFactory.CreateProgram();

        //Act
        string? withoutProgram = await CodeOfAsync(static void() =>
        {
            ObservationBlockFactory.Create().Schedule(program: null);
        });
        string? withProgram = await CodeOfAsync(void() =>
        {
            Create().Schedule(program);
        });

        //Assert
        await Assert.That(withoutProgram).IsEqualTo(ErrorCodes.ObProgramMismatch);
        await Assert.That(withProgram).IsEqualTo(ErrorCodes.ObProgramMismatch);
    }

    [Test]
    public async Task Block_IsNeitherDisplacedNorMovedNorRemoved()
    {
        //Arrange
        ObservationBlock block = Create();
        block.Schedule(program: null);

        //Act
        string? preempted = await CodeOfAsync(void() =>
        {
            block.ReturnToPending(program: null, ReturnReason.Preempted);
        });
        string? removed = await CodeOfAsync(void() =>
        {
            block.ReturnToPending(program: null, ReturnReason.Removed);
        });
        string? moved = await CodeOfAsync(block.RequireMovable);

        //Assert
        await Assert.That(preempted).IsEqualTo(ErrorCodes.TooFixed);
        await Assert.That(removed).IsEqualTo(ErrorCodes.TooFixed);
        await Assert.That(moved).IsEqualTo(ErrorCodes.TooFixed);
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
    }

    [Test]
    public async Task ReplaceDependencies_RejectsAnotherTargetOfOpportunity()
    {
        //Act
        string? code = await CodeOfAsync(static void() =>
        {
            Create().ReplaceDependencies([new Predecessor(Create(), LagMinutes: 0)]);
        });

        //Assert
        await Assert.That(code).IsEqualTo(ErrorCodes.DependencyOtherProgram);
    }
    #endregion
}