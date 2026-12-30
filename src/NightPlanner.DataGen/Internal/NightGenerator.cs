using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates nights and installs instruments for them.</summary>
internal static class NightGenerator
{
    /// <summary>Installs instruments, at least one on every telescope.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="telescopes">Telescopes of the site.</param>
    /// <param name="instruments">Instruments of the site.</param>
    /// <param name="random">Source of random values.</param>
    private static void Install(Night night, List<Telescope> telescopes, List<Instrument> instruments, DataRandom random)
    {
        //First one instrument per telescope: instrument i is compatible with telescope i.
        for(int t = 0; t < telescopes.Count; t++)
        {
            Telescope telescope = telescopes[t];
            IEnumerable<Instrument> extra = instruments.Skip(telescopes.Count);
            List<Instrument> spares = extra.Where(i => i.IsCompatibleWith(telescope.Id) && !night.IsInstalled(i.Id)).ToList();
            bool useSpare = spares.Count > 0 && random.Chance(40);
            night.Install(useSpare ? random.Pick(spares) : instruments[t], telescope);
        }
        foreach(Telescope telescope in telescopes)
        {
            List<Instrument> free = instruments.Where(i => i.IsCompatibleWith(telescope.Id) && !night.IsInstalled(i.Id)).ToList();
            if(CanInstall(telescope, free))
            {
                night.Install(random.Pick(free), telescope);
            }
        }

        bool CanInstall(Telescope telescope, List<Instrument> free)
        {
            return night.CountInstalledOn(telescope.Id) < telescope.Ports && free.Count > 0;
        }
    }

    /// <summary>Returns what happens with the plan of the night.</summary>
    /// <param name="index">Zero-based index of the night.</param>
    /// <param name="profile">Amounts of data to generate.</param>
    /// <returns>The stage of the plan.</returns>
    private static PlanStage StageOf(int index, ScaleProfile profile)
    {
        //The night before the date still lasts at the current moment at some sites, so it is neither completed nor published.
        if(index < profile.PastNights - 1)
        {
            return PlanStage.Completed;
        }
        return IsPublished() ? PlanStage.Published : PlanStage.Unplanned;

        bool IsPublished()
        {
            return index >= profile.PastNights && index < profile.PastNights + profile.PublishedPlanNights;
        }
    }

    /// <summary>Returns the moment of publication: a day before the night, but not in the future.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="now">Moment for which the data is generated.</param>
    /// <returns>The moment of publication, UTC.</returns>
    private static DateTimeOffset PublicationTime(Night night, DateTimeOffset now)
    {
        DateTimeOffset dayBefore = night.Start.AddDays(-1);
        return dayBefore < now ? dayBefore : now;
    }

    /// <summary>Generates the nights of all the sites.</summary>
    /// <param name="profile">Amounts of data to generate.</param>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <param name="options">Options of the generated data.</param>
    /// <returns>The generated nights.</returns>
    public static NightSchedule Generate(ScaleProfile profile, Catalog catalog, GenerationOptions options)
    {
        DataRandom random = new(options.Seed, "nights");
        DateOnly firstDate = options.Date.AddDays(-profile.PastNights);
        List<NightContext> nights = [];
        for(int s = 0; s < catalog.Sites.Count; s++)
        {
            Site site = catalog.Sites[s];
            SiteProfile siteProfile = catalog.SiteProfiles[s];
            List<Telescope> telescopes = catalog.Telescopes.Where(t => t.SiteId == site.Id).ToList();
            List<Instrument> instruments = catalog.Instruments.Where(i => i.SiteId == site.Id).ToList();
            for(int index = 0; index < profile.Nights; index++)
            {
                DateTimeOffset midnight = new(firstDate.AddDays(index), TimeOnly.MinValue, TimeSpan.Zero);
                DateTimeOffset start = midnight.AddMinutes(siteProfile.NightStartMinute + random.Between(-10, 10));
                DateTimeOffset end = start.AddMinutes(siteProfile.NightMinutes + random.Between(-15, 15));
                Night night = new(site, start, end)
                {
                    Id = nights.Count + 1,
                };
                Install(night, telescopes, instruments, random);
                nights.Add(new NightContext(s, index, night, StageOf(index, profile), PublicationTime(night, options.Now)));
            }
        }
        return new NightSchedule(nights);
    }
}