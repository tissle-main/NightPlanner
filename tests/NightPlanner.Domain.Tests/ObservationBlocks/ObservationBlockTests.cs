using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;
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
    private static Predecessor After(int id, int lagMinutes)
    {
        return new Predecessor(EntityId.Assign(Create(), id), lagMinutes);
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
    [Arguments(-1, null, ErrorCodes.ObMaxMoonIlluminationInvalid)]
    [Arguments(101, null, ErrorCodes.ObMaxMoonIlluminationInvalid)]
    [Arguments(null, -0.1, ErrorCodes.ObMinMoonDistanceInvalid)]
    [Arguments(null, 180.1, ErrorCodes.ObMinMoonDistanceInvalid)]
    public async Task Constructor_Throws_WhenMoonLimitIsOutOfRange(int? maxIllumination, double? minDistance, string expectedCode)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new ObservationBlock(
                programId: 1,
                targetId: 1,
                durationMinutes: 60,
                requiredCapabilities: ["imaging"],
                maxCloudCover: 30m,
                maxSeeing: 1.2m,
                earliestStart: null,
                latestStart: null,
                submittedAt: ObservationBlockFactory.SubmittedAt,
                maxMoonIllumination: maxIllumination,
                minMoonDistanceDeg: minDistance
            );
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(expectedCode);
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
        block.ReplaceDependencies([After(7, lagMinutes: 0)]);

        //Act
        block.ReplaceDependencies([After(8, lagMinutes: 30), After(9, lagMinutes: 0)]);
        List<int> predecessorIds = block.Dependencies.Select(d => d.PredecessorId).ToList();

        //Assert
        await Assert.That(string.Join(',', predecessorIds)).IsEqualTo("8,9");
    }

    [Test]
    public async Task ReplaceDependencies_KeepsInstance_WhenDependencyIsUnchanged()
    {
        //Arrange
        ObservationBlock block = Create();
        block.ReplaceDependencies([After(7, lagMinutes: 5)]);
        Dependency original = block.Dependencies[0];

        //Act
        block.ReplaceDependencies([After(7, lagMinutes: 5), After(8, lagMinutes: 0)]);

        //Assert
        await Assert.That(ReferenceEquals(block.Dependencies[0], original)).IsTrue();
    }

    [Test]
    public async Task ReplaceDependencies_Throws_WhenPredecessorRepeats()
    {
        //Arrange
        ObservationBlock block = Create();

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([After(8, lagMinutes: 0), After(8, lagMinutes: 15)]);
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
            block.ReplaceDependencies([After(7, lagMinutes: 0), new Predecessor(block, LagMinutes: 0)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencySelf);
        await Assert.That(block.Dependencies).IsEmpty();
    }

    [Test]
    public async Task ReplaceDependencies_Throws_WhenPredecessorBelongsToAnotherProgram()
    {
        //Arrange
        ObservationBlock block = Create();
        ObservationBlock foreign = EntityId.Assign(ObservationBlockFactory.Create(), 7);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([new Predecessor(foreign, LagMinutes: 0)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencyOtherProgram);
    }

    [Test]
    [Arguments(ObservationBlockStatus.Withdrawn)]
    [Arguments(ObservationBlockStatus.Cancelled)]
    [Arguments(ObservationBlockStatus.Abandoned)]
    public async Task ReplaceDependencies_Throws_WhenPredecessorIsUnavailable(ObservationBlockStatus status)
    {
        //Arrange
        ObservationBlock block = ObservationBlockFactory.Create();
        ObservationBlock predecessor = ObservationBlockFactory.CreateInStatus(status, ObservationBlockFactory.CreateProgram());
        EntityId.Assign(predecessor, 7);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.ReplaceDependencies([new Predecessor(predecessor, LagMinutes: 0)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.DependencyPredecessorUnavailable);
    }

    [Test]
    [Arguments(ObservationBlockStatus.Pending)]
    [Arguments(ObservationBlockStatus.Scheduled)]
    [Arguments(ObservationBlockStatus.InProgress)]
    [Arguments(ObservationBlockStatus.Completed)]
    public async Task ReplaceDependencies_AcceptsPredecessorThatCanStillComplete(ObservationBlockStatus status)
    {
        //Arrange
        ObservationBlock block = ObservationBlockFactory.Create();
        ObservationBlock predecessor = ObservationBlockFactory.CreateInStatus(status, ObservationBlockFactory.CreateProgram());
        EntityId.Assign(predecessor, 7);

        //Act
        block.ReplaceDependencies([new Predecessor(predecessor, LagMinutes: 0)]);

        //Assert
        await Assert.That(block.Dependencies.Count).IsEqualTo(1);
    }

    [Test]
    public async Task RequireCoveredBy_AcceptsInstrumentWithAllRequirements()
    {
        //Arrange
        ObservationBlock block = ObservationBlockFactory.Create();
        Instrument[] instruments = [new(1, "IMG", ["imaging"]), new(1, "SPEC", ["spectroscopy", "slit:1.0", "slit:2.0"])];

        //Act //Assert
        await Assert.That(void() =>
        {
            block.RequireCoveredBy(instruments);
        }).ThrowsNothing();
    }

    [Test]
    public async Task RequireCoveredBy_Throws_WhenRequirementsAreSplitBetweenInstruments()
    {
        //Arrange
        ObservationBlock block = ObservationBlockFactory.Create();
        Instrument[] instruments = [new(1, "SPEC-1", ["spectroscopy"]), new(1, "SPEC-2", ["slit:1.0"])];

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            block.RequireCoveredBy(instruments);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.ObNoCapableInstrument);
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