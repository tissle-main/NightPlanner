using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Scoring;

namespace NightPlanner.Planning.Tests.Scoring;

public sealed class ObservationScoreTests
{
    [Test]
    [Arguments(ProgramCategory.A, false, 0, 100)]
    [Arguments(ProgramCategory.B, false, 7, 74)]
    [Arguments(ProgramCategory.C, false, 15, 60)]
    [Arguments(ProgramCategory.C, false, 16, 60)]
    [Arguments(ProgramCategory.A, true, 40, 180)]
    [Arguments(ProgramCategory.A, false, -3, 100)]
    public async Task Of_AddsWaitingAndTimeCriticalBonuses(ProgramCategory category, bool timeCritical, int waitingNights, int expected)
    {
        //Arrange
        DateOnly night = new(2026, 3, 14);

        //Act
        int score = ObservationScore.Of(category, timeCritical, night.AddDays(-waitingNights), night);

        //Assert
        await Assert.That(score).IsEqualTo(expected);
    }

    [Test]
    public async Task PlanValue_WeighsScoresByHours()
    {
        //Act
        decimal value = ObservationScore.PlanValue([(100, 90), (30, 20)]);

        //Assert
        await Assert.That(value).IsEqualTo(160m);
    }
}