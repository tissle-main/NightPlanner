using NightPlanner.Domain.Common;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Domain.Tests.Targets;

public sealed class TargetTests
{
    [Test]
    [Arguments(-0.001)]
    [Arguments(360d)]
    public async Task Constructor_Throws_WhenRightAscensionIsOutOfRange(double rightAscensionDeg)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Target("M31", rightAscensionDeg, declinationDeg: 41.27);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TargetRightAscensionInvalid);
    }

    [Test]
    [Arguments(-90.001)]
    [Arguments(90.001)]
    public async Task Constructor_Throws_WhenDeclinationIsOutOfRange(double declinationDeg)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Target("M31", rightAscensionDeg: 10.68, declinationDeg);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TargetDeclinationInvalid);
        await Assert.That(exception.Kind).IsEqualTo(DomainErrorKind.Validation);
    }

    [Test]
    public async Task Constructor_AcceptsCelestialPole()
    {
        //Act
        Target target = new("Polaris area", rightAscensionDeg: 0d, declinationDeg: 90d);

        //Assert
        await Assert.That(target.DeclinationDeg).IsEqualTo(90d);
    }
}