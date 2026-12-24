using NightPlanner.Domain.Targets;

namespace NightPlanner.Domain.Tests.Targets;

public sealed class SlewTimeTests
{
    [Test]
    public async Task Minutes_MatchesSpecificationExample()
    {
        //Act
        int minutes = SlewTime.Minutes(new SkyDirection(10, 20), new SkyDirection(40, 20), slewRateDegPerMin: 10, settleMinutes: 2);

        //Assert
        await Assert.That(minutes).IsEqualTo(5);
    }

    [Test]
    [Arguments(30d, 3)]
    [Arguments(30.001, 4)]
    [Arguments(0d, 0)]
    public async Task Minutes_RoundsUpOnlyRealRemainder(double distanceDeg, int expected)
    {
        //Act: along the equator and from many starting points, because the error of the angle depends on the position.
        IEnumerable<int> minutes = Enumerable.Range(0, 360).Select(
            ra => SlewTime.Minutes(new SkyDirection(ra, 0), new SkyDirection(ra + distanceDeg, 0), slewRateDegPerMin: 10, settleMinutes: 0)
        );
        List<int> distinct = minutes.Distinct().ToList();

        //Assert
        await Assert.That(distinct).IsEquivalentTo([expected]);
    }
}