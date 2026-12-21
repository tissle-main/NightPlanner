using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Tests.Fakes;

namespace NightPlanner.Domain.Tests.Sites;

public sealed class InstrumentTests
{
    #region Static
    private static Telescope CreateTelescope(int siteId)
    {
        Telescope telescope = new(siteId, "T1", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: 1);
        return EntityId.Assign(telescope, 1);
    }
    #endregion

    #region Instance
    /// <remarks>Spec section 3, rule I5 example.</remarks>
    [Test]
    public async Task Covers_IsTrue_WhenCapabilitiesContainAllRequirements()
    {
        //Arrange
        Instrument spectrograph = new(1, "SPEC-1", ["spectroscopy", "slit:1.0", "slit:2.0"]);

        //Act
        bool covers = spectrograph.Covers(["spectroscopy", "slit:1.0"]);

        //Assert
        await Assert.That(covers).IsTrue();
    }

    [Test]
    public async Task Covers_IsFalse_WhenARequirementIsMissing()
    {
        //Arrange
        Instrument camera = new(1, "IMG-2", ["imaging", "filter:R"]);

        //Act
        bool covers = camera.Covers(["spectroscopy", "slit:1.0"]);

        //Assert
        await Assert.That(covers).IsFalse();
    }

    [Test]
    public async Task AllowOn_MakesInstrumentCompatible()
    {
        //Arrange
        Instrument instrument = new(1, "IMG-2", ["imaging"]);

        //Act
        instrument.AllowOn(CreateTelescope(siteId: 1));

        //Assert
        await Assert.That(instrument.IsCompatibleWith(1)).IsTrue();
    }

    [Test]
    public async Task AllowOn_Throws_WhenTelescopeIsOnAnotherSite()
    {
        //Arrange
        Instrument instrument = new(1, "IMG-2", ["imaging"]);
        Telescope telescope = CreateTelescope(siteId: 2);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            instrument.AllowOn(telescope);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentOtherSite);
    }

    [Test]
    public async Task Constructor_Throws_WhenCapabilityIsBlank()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new Instrument(1, "IMG-2", ["imaging", " "]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentCapabilityInvalid);
    }

    [Test]
    [Arguments("Imaging")]
    [Arguments("1imaging")]
    [Arguments("filter:")]
    [Arguments("filter::R")]
    [Arguments("filter R")]
    [Arguments(":R")]
    [Arguments("slit:.5")]
    public async Task Constructor_Throws_WhenCapabilityHasInvalidFormat(string capability)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Instrument(1, "IMG-2", [capability]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentCapabilityInvalid);
    }

    [Test]
    [Arguments("imaging")]
    [Arguments("filter:R")]
    [Arguments("slit:1.0")]
    [Arguments("filter:r")]
    [Arguments("long-slit:H-alpha")]
    [Arguments("grism:600+")]
    public async Task Constructor_AcceptsCapability_WhenFormatIsValid(string capability)
    {
        //Act
        Instrument instrument = new(1, "IMG-2", [capability]);

        //Assert
        await Assert.That(instrument.Capabilities.Single()).IsEqualTo(capability);
    }

    [Test]
    public async Task Constructor_KeepsBothFilters_WhenOnlyParameterCaseDiffers()
    {
        //Act
        Instrument camera = new(1, "IMG-2", ["filter:R", "filter:r"]);

        //Assert
        await Assert.That(camera.Capabilities).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Constructor_Throws_WhenCapabilityIsLongerThanColumn()
    {
        //Arrange
        string capability = "filter:" + new string('R', Capabilities.NameMaxLength);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Instrument(1, "IMG-2", [capability]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentCapabilityInvalid);
    }

    [Test]
    [Arguments(0)]
    [Arguments(Telescope.MaxPorts + 1)]
    public async Task TelescopeConstructor_Throws_WhenPortsAreOutOfRange(int ports)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Telescope(1, "T1", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: ports);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TelescopePortsInvalid);
    }
    #endregion
}