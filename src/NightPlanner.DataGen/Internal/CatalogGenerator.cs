using System.Globalization;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Internal;

internal static class CatalogGenerator
{
    private static readonly int[] SlewRates = [5, 8, 10];
    private static readonly string[][][] InstrumentKinds =
    [
        [
            ["imaging", "filter:B", "filter:V", "filter:R"],
            ["spectroscopy", "slit:1.0", "slit:2.0"],
            ["imaging", "filter:g", "filter:r", "filter:i"],
            ["spectroscopy", "slit:0.7", "slit:1.0"],
        ],
        [
            ["imaging", "filter:U", "filter:I", "filter:H-alpha"],
            ["spectroscopy", "slit:1.2", "slit:2.5"],
            ["imaging", "filter:u", "filter:z", "filter:y"],
            ["spectroscopy", "slit:0.8", "slit:1.2"],
        ],
        [
            ["imaging", "filter:J", "filter:H", "filter:K"],
            ["spectroscopy", "slit:0.5", "slit:1.5"],
            ["imaging", "filter:L", "filter:M", "filter:N"],
            ["spectroscopy", "slit:0.3", "slit:0.5"],
        ],
    ];

    private static List<Telescope> GenerateTelescopes(ScaleProfile profile, List<Site> sites, ulong seed)
    {
        DataRandom random = new(seed, "telescopes");
        List<Telescope> telescopes = [];
        for(int s = 0; s < sites.Count; s++)
        {
            for(int t = 0; t < profile.TelescopesPerSite[s]; t++)
            {
                Telescope telescope = new(
                    siteId: sites[s].Id,
                    name: string.Create(CultureInfo.InvariantCulture, $"T{t + 1}"),
                    changeOverMinutes: random.Between(10, 20),
                    slewRateDegPerMin: random.Pick(SlewRates),
                    settleMinutes: random.Between(1, 3),
                    ports: t == 0 ? 2 : 1
                )
                {
                    Id = telescopes.Count + 1,
                };
                telescopes.Add(telescope);
            }
        }
        return telescopes;
    }
    private static List<Instrument> GenerateInstruments(ScaleProfile profile, List<Site> sites, IReadOnlyList<Telescope> telescopes)
    {
        List<Instrument> instruments = [];
        for(int s = 0; s < sites.Count; s++)
        {
            Site site = sites[s];
            string[][] kinds = InstrumentKinds[s];
            List<Telescope> own = telescopes.Where(t => t.SiteId == site.Id).ToList();
            for(int i = 0; i < profile.InstrumentsPerSite; i++)
            {
                string[] capabilities = kinds[i % kinds.Length];
                string prefix = capabilities[0] == "imaging" ? "IMG" : "SPEC";
                Instrument instrument = new(site.Id, string.Create(CultureInfo.InvariantCulture, $"{prefix}-{instruments.Count + 1}"), capabilities)
                {
                    Id = instruments.Count + 1,
                };
                instrument.AllowOn(own[i % own.Count]);
                if(i >= own.Count)
                {
                    instrument.AllowOn(own[(i + 1) % own.Count]);
                }
                instruments.Add(instrument);
            }
        }
        return instruments;
    }
    public static Catalog Generate(ScaleProfile profile, ulong seed)
    {
        List<Site> sites = profile.Sites.Select(
            selector: static Site(SiteProfile p, int index) =>
            {
                return new Site(p.Name, p.TimeZoneId)
                {
                    Id = index + 1,
                };
            }
        ).ToList();
        List<Telescope> telescopes = GenerateTelescopes(profile, sites, seed);
        List<Instrument> instruments = GenerateInstruments(profile, sites, telescopes);

        DataRandom random = new(seed, "targets");
        int neverVisibleCount = Math.Max(2, profile.Targets / 100);
        int shortVisibleCount = Math.Max(3, profile.Targets * 3 / 100);
        int lastShortVisibleId = neverVisibleCount + shortVisibleCount;
        List<Target> targets = [];
        HashSet<int> neverVisible = [];
        HashSet<int> shortVisible = [];
        for(int id = 1; id <= profile.Targets; id++)
        {
            double rightAscension = random.Next(36_000) / 100d;
            double declination = random.Between(-5_000, 5_000) / 100d;
            if(id <= neverVisibleCount)
            {
                declination = -89d;
                neverVisible.Add(id);
            }
            else if(id <= lastShortVisibleId)
            {
                shortVisible.Add(id);
            }
            Target target = new(string.Create(CultureInfo.InvariantCulture, $"TGT-{id:D5}"), rightAscension, declination)
            {
                Id = id,
            };
            targets.Add(target);
        }
        return new Catalog(
            SiteProfiles: profile.Sites,
            Sites: sites,
            Telescopes: telescopes,
            Instruments: instruments,
            Targets: targets,
            NeverVisible: neverVisible,
            ShortVisible: shortVisible
        );
    }
}