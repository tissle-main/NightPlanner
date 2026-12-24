using NightPlanner.Domain.Targets;

namespace NightPlanner.Domain.Tests.Targets;

public sealed class SkyDirectionTests
{
    [Test]
    public async Task DegreesTo_MatchesSpecificationExample()
    {
        //Act
        double distance = new SkyDirection(10, 20).DegreesTo(new SkyDirection(40, 20));

        //Assert
        await Assert.That(distance).IsEqualTo(28.15).Within(0.01);
    }

    [Test]
    public async Task DegreesTo_ReturnsZero_ForSameTarget()
    {
        //Act
        double distance = new SkyDirection(83.82, -5.39).DegreesTo(new SkyDirection(83.82, -5.39));

        //Assert
        await Assert.That(distance).IsEqualTo(0d);
    }

    [Test]
    public async Task DegreesTo_Returns180_ForOppositePoints()
    {
        //Act
        double distance = new SkyDirection(0, 0).DegreesTo(new SkyDirection(180, 0));

        //Assert
        await Assert.That(distance).IsEqualTo(180d).Within(1e-9);
    }

    [Test]
    public async Task DegreesTo_ReturnsExactlyZero_ForIdenticalPointsAcrossSky()
    {
        //Act
        double maxDistance = 0;
        for(double ra = 0; ra < 360; ra += 7.3)
        {
            for(double dec = -90; dec <= 90; dec += 4.7)
            {
                maxDistance = Math.Max(maxDistance, new SkyDirection(ra, dec).DegreesTo(new SkyDirection(ra, dec)));
            }
        }

        //Assert
        await Assert.That(maxDistance).IsEqualTo(0d);
    }
}