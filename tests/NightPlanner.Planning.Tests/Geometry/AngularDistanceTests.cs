using NightPlanner.Planning.Geometry;

namespace NightPlanner.Planning.Tests.Geometry;

public sealed class AngularDistanceTests
{
    [Test]
    public async Task Degrees_MatchesSpecificationExample()
    {
        //Act
        double distance = AngularDistance.Degrees(10, 20, 40, 20);

        //Assert
        await Assert.That(distance).IsEqualTo(28.15).Within(0.01);
    }

    [Test]
    public async Task Degrees_ReturnsZero_ForSameTarget()
    {
        //Act
        double distance = AngularDistance.Degrees(83.82, -5.39, 83.82, -5.39);

        //Assert
        await Assert.That(distance).IsEqualTo(0d);
    }

    [Test]
    public async Task Degrees_Returns180_ForOppositePoints()
    {
        //Act
        double distance = AngularDistance.Degrees(0, 0, 180, 0);

        //Assert
        await Assert.That(distance).IsEqualTo(180d).Within(1e-9);
    }

    [Test]
    public async Task Degrees_ReturnsExactlyZero_ForIdenticalPointsAcrossSky()
    {
        //Act
        double maxDistance = 0;
        for(double ra = 0; ra < 360; ra += 7.3)
        {
            for(double dec = -90; dec <= 90; dec += 4.7)
            {
                maxDistance = Math.Max(maxDistance, AngularDistance.Degrees(ra, dec, ra, dec));
            }
        }

        //Assert
        await Assert.That(maxDistance).IsEqualTo(0d);
    }
}