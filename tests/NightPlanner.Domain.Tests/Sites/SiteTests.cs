using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Tests.Sites;

public sealed class SiteTests
{
    [Test]
    public async Task Constructor_TrimsName()
    {
        //Act
        Site site = new("  Cerro Tololo  ", "America/Santiago");

        //Assert
        await Assert.That(site.Name).IsEqualTo("Cerro Tololo");
        await Assert.That(site.TimeZoneId).IsEqualTo("America/Santiago");
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Constructor_Throws_WhenNameIsBlank(string name)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new Site(name, "UTC");
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo("site_name_required");
    }

    [Test]
    public async Task Constructor_Throws_WhenTimeZoneIsUnknown()
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(static void() =>
        {
            _ = new Site("Paranal", "Mars/Olympus_Mons");
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo("site_time_zone_unknown");
    }
}