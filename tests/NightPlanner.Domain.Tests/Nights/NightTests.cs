using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Tests.Fakes;

namespace NightPlanner.Domain.Tests.Nights;

public sealed class NightTests
{
    #region Static
    private const int SiteId = 1;

    private static readonly DateTimeOffset Dusk = new(2026, 3, 14, 23, 30, 0, TimeSpan.Zero);

    private static Site CreateSite(string timeZoneId)
    {
        return EntityId.Assign(new Site("Cerro Tololo", timeZoneId), SiteId);
    }
    private static Night CreateNight()
    {
        return new Night(CreateSite("America/Santiago"), Dusk, Dusk.AddHours(9));
    }
    private static Telescope CreateTelescope(int id, int siteId = SiteId, int ports = 1)
    {
        Telescope telescope = new(siteId, $"T{id}", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: ports);
        return EntityId.Assign(telescope, id);
    }
    private static Instrument CreateInstrument(int id, params Telescope[] compatibleTelescopes)
    {
        Instrument instrument = EntityId.Assign(new Instrument(SiteId, $"INS-{id}", ["imaging"]), id);
        foreach(Telescope telescope in compatibleTelescopes)
        {
            instrument.AllowOn(telescope);
        }
        return instrument;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Constructor_AcceptsNightCrossingMidnight()
    {
        //Act
        Night night = CreateNight();

        //Assert
        await Assert.That(night.Interval.DurationMinutes).IsEqualTo(9 * 60);
        await Assert.That(night.End.Date).IsEqualTo(new DateTime(2026, 3, 15));
    }

    [Test]
    public async Task Constructor_SetsDateToLocalDateOfStart()
    {
        //Act
        Night night = CreateNight();

        //Assert
        await Assert.That(night.Date).IsEqualTo(new DateOnly(2026, 3, 14));
    }

    [Test]
    public async Task Constructor_SetsLocalDate_WhenNightStartsAfterMidnightUtc()
    {
        //Arrange
        Site site = CreateSite("Pacific/Honolulu");
        DateTimeOffset start = new(2026, 3, 15, 4, 30, 0, TimeSpan.Zero);

        //Act
        Night night = new(site, start, start.AddHours(11));

        //Assert
        await Assert.That(night.Date).IsEqualTo(new DateOnly(2026, 3, 14));
        await Assert.That(night.SiteId).IsEqualTo(SiteId);
    }

    [Test]
    public async Task Install_AddsInstrumentToTelescope()
    {
        //Arrange
        Night night = CreateNight();
        Telescope telescope = CreateTelescope(1);
        Instrument instrument = CreateInstrument(10, telescope);

        //Act
        night.Install(instrument, telescope);

        //Assert
        await Assert.That(night.IsInstalled(10)).IsTrue();
        await Assert.That(night.CountInstalledOn(1)).IsEqualTo(1);
    }

    [Test]
    public async Task Install_Throws_WhenInstrumentIsIncompatible()
    {
        //Arrange
        Night night = CreateNight();
        Telescope telescope = CreateTelescope(1);
        Instrument instrument = CreateInstrument(10, CreateTelescope(2));

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            night.Install(instrument, telescope);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentIncompatible);
    }

    [Test]
    public async Task Install_Throws_WhenInstrumentIsAlreadyOnAnotherTelescope()
    {
        //Arrange
        Night night = CreateNight();
        Telescope first = CreateTelescope(1);
        Telescope second = CreateTelescope(2);
        Instrument instrument = CreateInstrument(10, first, second);
        night.Install(instrument, first);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            night.Install(instrument, second);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.InstrumentAlreadyInstalled);
    }

    [Test]
    public async Task Install_Throws_WhenTelescopePortsAreTaken()
    {
        //Arrange
        Night night = CreateNight();
        Telescope telescope = CreateTelescope(1, ports: 1);
        night.Install(CreateInstrument(10, telescope), telescope);
        Instrument second = CreateInstrument(11, telescope);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            night.Install(second, telescope);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TelescopePortsExhausted);
    }

    [Test]
    public async Task Install_Throws_WhenTelescopeIsOnAnotherSite()
    {
        //Arrange
        Night night = CreateNight();
        Telescope telescope = CreateTelescope(1, siteId: SiteId + 1);
        Instrument instrument = EntityId.Assign(new Instrument(SiteId + 1, "INS-10", ["imaging"]), 10);
        instrument.AllowOn(telescope);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            night.Install(instrument, telescope);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TelescopeOtherSite);
    }

    [Test]
    public async Task Reconfigure_KeepsMovesAddsAndRemovesInstruments()
    {
        //Arrange
        Night night = CreateNight();
        Telescope first = CreateTelescope(1, ports: 2);
        Telescope second = CreateTelescope(2, ports: 2);
        Instrument kept = CreateInstrument(10, first);
        Instrument moved = CreateInstrument(11, first, second);
        Instrument removed = CreateInstrument(12, second);
        Instrument added = CreateInstrument(13, second);
        night.Install(kept, first);
        night.Install(moved, first);
        night.Install(removed, second);
        InstrumentInstallation movedInstallation = night.Installations.Single(i => i.InstrumentId == moved.Id);

        //Act
        night.Reconfigure([(kept, first), (moved, second), (added, second)]);

        //Assert
        IEnumerable<string> installed = night.Installations.OrderBy(i => i.InstrumentId).Select(i => $"{i.InstrumentId}@{i.TelescopeId}");
        await Assert.That(string.Join(' ', installed)).IsEqualTo("10@1 11@2 13@2");
        await Assert.That(night.Installations.Contains(movedInstallation)).IsTrue();
    }

    [Test]
    public async Task Reconfigure_ChangesNothing_WhenConfigurationIsWrong()
    {
        //Arrange
        Night night = CreateNight();
        Telescope telescope = CreateTelescope(1);
        Instrument current = CreateInstrument(10, telescope);
        night.Install(current, telescope);
        Instrument first = CreateInstrument(11, telescope);
        Instrument second = CreateInstrument(12, telescope);

        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            night.Reconfigure([(first, telescope), (second, telescope)]);
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.TelescopePortsExhausted);
        await Assert.That(night.Installations.Single().InstrumentId).IsEqualTo(current.Id);
    }

    [Test]
    [Arguments(-1, true)]
    [Arguments(0, false)]
    [Arguments(1, false)]
    public async Task RequireStarted_Throws_BeforeStartOfNight(int minutesAfterStart, bool early)
    {
        //Arrange
        Night night = CreateNight();
        DomainException? exception = null;

        //Act
        try
        {
            night.RequireStarted(night.Start.AddMinutes(minutesAfterStart));
        }
        catch(DomainException caught)
        {
            exception = caught;
        }

        //Assert
        await Assert.That(exception?.Code).IsEqualTo(early ? ErrorCodes.NightNotStarted : null);
    }

    [Test]
    [Arguments(-1, false)]
    [Arguments(0, true)]
    [Arguments(1, true)]
    public async Task RequireNotEnded_Throws_FromEndOfNight(int minutesAfterEnd, bool ended)
    {
        //Arrange
        Night night = CreateNight();
        DomainException? exception = null;

        //Act
        try
        {
            night.RequireNotEnded(night.End.AddMinutes(minutesAfterEnd));
        }
        catch(DomainException caught)
        {
            exception = caught;
        }

        //Assert
        await Assert.That(exception?.Code).IsEqualTo(ended ? ErrorCodes.NightEnded : null);
    }
    #endregion
}