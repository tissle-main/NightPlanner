using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Tests.Fakes;

namespace NightPlanner.Domain.Tests.ObservationBlocks;

public sealed class ObservationBlockTests
{
    #region Static
    private static ObservationBlock Create(
        int durationMinutes = 60,
        decimal maxCloudCover = 30m,
        decimal maxSeeing = 1.2m,
        DateTimeOffset? earliestStart = null,
        DateTimeOffset? latestStart = null
    )
    {
        return new ObservationBlock(
            programId: 1,
            targetId: 1,
            durationMinutes: durationMinutes,
            requiredCapabilities: ["spectroscopy"],
            maxCloudCover: maxCloudCover,
            maxSeeing: maxSeeing,
            earliestStart: earliestStart,
            latestStart: latestStart,
            submittedAt: ObservationBlockFactory.SubmittedAt
        );
    }
    #endregion

    #region Instance
    [Test]
    public async Task Constructor_CreatesPendingBlockWithNormalizedCapabilities()
    {
        //Act
        ObservationBlock block = new(
            programId: 1,
            targetId: 1,
            durationMinutes: 60,
            requiredCapabilities: [" spectroscopy ", "slit:1.0", "spectroscopy"],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: ObservationBlockFactory.SubmittedAt
        );
        string capabilities = string.Join(',', block.RequiredCapabilities);

        //Assert
        await Assert.That(block.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(block.IsTimeCritical).IsFalse();
        await Assert.That(capabilities).IsEqualTo("slit:1.0,spectroscopy");
    }

    [Test]
    [Arguments(ObservationBlock.MinDurationMinutes - 1)]
    [Arguments(ObservationBlock.MaxDurationMinutes + 1)]
    public async Task Constructor_Throws_WhenDurationIsOutOfRange(int durationMinutes)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = Create(durationMinutes: durationMinutes);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObDurationInvalid);
    }

    [Test]
    [Arguments(ObservationBlock.MinDurationMinutes)]
    [Arguments(ObservationBlock.MaxDurationMinutes)]
    public async Task Constructor_AcceptsDurationBounds(int durationMinutes)
    {
        //Act
        ObservationBlock block = Create(durationMinutes: durationMinutes);

        //Assert
        await Assert.That(block.DurationMinutes).IsEqualTo(durationMinutes);
    }

    [Test]
    [Arguments(-0.1)]
    [Arguments(100.1)]
    public async Task Constructor_Throws_WhenMaxCloudCoverIsOutOfRange(decimal maxCloudCover)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = Create(maxCloudCover: maxCloudCover);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObMaxCloudCoverInvalid);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task Constructor_Throws_WhenMaxSeeingIsNotPositive(decimal maxSeeing)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = Create(maxSeeing: maxSeeing);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObMaxSeeingInvalid);
    }

    [Test]
    public async Task Constructor_CreatesTimeCriticalBlock_WhenStartWindowIsSet()
    {
        //Arrange
        DateTimeOffset earliest = ObservationBlockFactory.NightTime;

        //Act
        ObservationBlock block = Create(earliestStart: earliest, latestStart: earliest);

        //Assert
        await Assert.That(block.IsTimeCritical).IsTrue();
        await Assert.That(block.LatestStart).IsEqualTo(earliest);
    }

    [Test]
    public async Task Constructor_Throws_WhenEarliestStartIsAfterLatestStart()
    {
        //Arrange
        DateTimeOffset earliest = ObservationBlockFactory.NightTime;

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = Create(earliestStart: earliest, latestStart: earliest.AddMinutes(-1));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObStartWindowInvalid);
    }

    [Test]
    public async Task Constructor_Throws_WhenOnlyOneStartBoundIsSet()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = Create(earliestStart: ObservationBlockFactory.NightTime);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObStartWindowIncomplete);
    }

    [Test]
    public async Task ReplaceDependencies_ReplacesPredecessors()
    {
        //Arrange
        ObservationBlock block = Create();
        block.ReplaceDependencies([new Dependency(predecessorId: 7, lagMinutes: 0)]);

        //Act
        block.ReplaceDependencies([new Dependency(predecessorId: 8, lagMinutes: 30), new Dependency(predecessorId: 9, lagMinutes: 0)]);
        List<int> predecessorIds = block.Dependencies.Select(static d => d.PredecessorId).ToList();

        //Assert
        await Assert.That(string.Join(',', predecessorIds)).IsEqualTo("8,9");
    }

    [Test]
    public async Task ReplaceDependencies_Throws_WhenPredecessorRepeats()
    {
        //Arrange
        ObservationBlock block = Create();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([new Dependency(predecessorId: 8, lagMinutes: 0), new Dependency(predecessorId: 8, lagMinutes: 15)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencyDuplicate);
        await Assert.That(block.Dependencies).IsEmpty();
    }

    [Test]
    public async Task ReplaceDependencies_Throws_WhenBlockDependsOnItself()
    {
        //Arrange
        ObservationBlock block = EntityId.Assign(Create(), 8);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([new Dependency(predecessorId: 7, lagMinutes: 0), new Dependency(predecessorId: 8, lagMinutes: 0)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencySelf);
        await Assert.That(block.Dependencies).IsEmpty();
    }

    [Test]
    public async Task ReplaceDependencies_Throws_WhenBlockIsNotPending()
    {
        //Arrange
        ObservationBlock block = ObservationBlockFactory.CreateInStatus(ObservationBlockStatus.Scheduled, ObservationBlockFactory.CreateProgram());

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObInvalidTransition);
    }

    [Test]
    public async Task DependencyConstructor_Throws_WhenLagIsNegative()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new Dependency(predecessorId: 1, lagMinutes: -1);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencyLagInvalid);
    }
    #endregion
}