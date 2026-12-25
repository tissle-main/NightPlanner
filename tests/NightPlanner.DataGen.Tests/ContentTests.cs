using NightPlanner.DataGen.Tests.Fakes;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Tests;

public sealed class ContentTests
{
    [Test]
    [Arguments(DataScale.Small, 1, 2, 4, 5, 60, 7, 2)]
    [Arguments(DataScale.Medium, 3, 8, 12, 60, 20_000, 270, 60)]
    public async Task Generate_HasSizesFromSpecification(
        DataScale scale,
        int sites,
        int telescopes,
        int instruments,
        int programs,
        int blocks,
        int nights,
        int series
    )
    {
        //Act
        DataSet data = DataSets.Get(scale);

        //Assert
        await Assert.That(data.Sites.Count).IsEqualTo(sites);
        await Assert.That(data.Telescopes.Count).IsEqualTo(telescopes);
        await Assert.That(data.Instruments.Count).IsEqualTo(instruments);
        await Assert.That(data.Programs.Count).IsEqualTo(programs);
        await Assert.That(data.ObservationBlocks.Count(b => b.SeriesId is null)).IsEqualTo(blocks);
        await Assert.That(data.Nights.Count).IsEqualTo(nights);
        await Assert.That(data.Series.Count).IsEqualTo(series);
        await Assert.That(data.ObservationBlocks.Count(b => b.SeriesId is not null)).IsEqualTo(data.Series.Sum(s => s.InstanceCount));
    }

    [Test]
    public async Task Generate_PublishesThirtyNightsPerSite_InMediumData()
    {
        //Act
        DataSet data = DataSets.Medium;
        Dictionary<int, int> siteByNight = data.Nights.ToDictionary(n => n.Id, n => n.SiteId);
        IEnumerable<NightPlan> published = data.Plans.Where(p => p.Status == NightPlanStatus.Published);
        List<int> publishedPerSite = published.GroupBy(p => siteByNight[p.NightId]).Select(g => g.Count()).ToList();

        //Assert
        await Assert.That(publishedPerSite.Count).IsEqualTo(3);
        await Assert.That(publishedPerSite.Min()).IsGreaterThanOrEqualTo(30);
    }

    [Test]
    public async Task Generate_HasAboutSevenThousandCandidatesPerSite_InMediumData()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        List<ObservationBlock> pending = data.ObservationBlocks.Where(b => b.Status == ObservationBlockStatus.Pending).ToList();

        //Act
        IEnumerable<IGrouping<int, Instrument>> sites = data.Instruments.GroupBy(i => i.SiteId);
        List<int> candidatesPerSite = sites.Select(site => pending.Count(b => site.Any(i => i.Covers(b.RequiredCapabilities)))).ToList();

        //Assert
        await Assert.That(candidatesPerSite.Count).IsEqualTo(3);
        await Assert.That(candidatesPerSite.Min()).IsGreaterThanOrEqualTo(6_300);
        await Assert.That(candidatesPerSite.Max()).IsLessThanOrEqualTo(7_700);
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_HasNightsAcrossMidnightUtcAndClosures(DataScale scale)
    {
        //Act
        DataSet data = DataSets.Get(scale);

        //Assert
        await Assert.That(data.Nights.Any(n => n.Start.UtcDateTime.Date != n.End.UtcDateTime.Date)).IsTrue();
        await Assert.That(data.WeatherForecastHours.Any(w => w.IsSiteClosed)).IsTrue();
        await Assert.That(data.Nights.Any(n =>
        {
            return data.WeatherForecastHours.Where(w => w.SiteId == n.SiteId && n.Interval.Overlaps(w.Interval)).All(w => w.IsSiteClosed);
        })).IsTrue();
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_HasMoonForEveryNightHour_AndBlocksWithMoonLimits(DataScale scale)
    {
        //Arrange
        DataSet data = DataSets.Get(scale);

        //Act
        HashSet<(int, DateTimeOffset)> moon = data.MoonHours.Select(m => (m.SiteId, m.Start)).ToHashSet();
        HashSet<(int, DateTimeOffset)> weather = data.WeatherForecastHours.Select(w => (w.SiteId, w.Start)).ToHashSet();
        IEnumerable<ObservationBlock> withLimits = data.ObservationBlocks.Where(
            b => b.MaxMoonIllumination is not null || b.MinMoonDistanceDeg is not null
        );
        List<ObservationBlock> limited = withLimits.ToList();

        //Assert
        await Assert.That(moon.SetEquals(weather)).IsTrue();
        await Assert.That(data.MoonHours.Any(m => m.IsUp)).IsTrue();
        await Assert.That(data.MoonHours.Any(m => !m.IsUp)).IsTrue();
        await Assert.That(limited.Any(b => b.MaxMoonIllumination is not null)).IsTrue();
        await Assert.That(limited.Any(b => b.MinMoonDistanceDeg is not null)).IsTrue();
        await Assert.That(limited.All(b => b.Status == ObservationBlockStatus.Pending)).IsTrue();
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_HasMaintenance_ThatDoesNotTouchPlans(DataScale scale)
    {
        //Arrange
        DataSet data = DataSets.Get(scale);

        //Act
        List<Assignment> assignments = data.Plans.SelectMany(p => p.Assignments).ToList();
        IEnumerable<MaintenanceWindow> broken = data.MaintenanceWindows.Where(
            w => assignments.Any(a => a.TelescopeId == w.TelescopeId && a.Interval.Overlaps(w.Interval))
        );

        //Assert
        await Assert.That(data.MaintenanceWindows.Count).IsGreaterThan(0);
        await Assert.That(broken).IsEmpty();
    }

    [Test]
    public async Task Generate_HasChainsDiamondsAndNearlyExhaustedPrograms()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        Dictionary<int, ObservationBlock> blocks = data.ObservationBlocks.ToDictionary(b => b.Id);

        //Act
        bool hasDiamond = data.ObservationBlocks.Any(b =>
        {
            return b.Dependencies.Count == 2 && Predecessors(b.Dependencies[0]).Intersect(Predecessors(b.Dependencies[1])).Any();
        });
        bool hasChain = data.ObservationBlocks.Any(b => Depth(b) >= 4);
        bool hasExhausted = data.Programs.Any(p => p.RemainingMinutes <= 30);

        //Assert
        await Assert.That(hasDiamond).IsTrue();
        await Assert.That(hasChain).IsTrue();
        await Assert.That(hasExhausted).IsTrue();

        IEnumerable<int> Predecessors(Dependency dependency)
        {
            return blocks[dependency.PredecessorId].Dependencies.Select(d => d.PredecessorId);
        }
        int Depth(ObservationBlock block)
        {
            if(block.Dependencies.Count == 0)
            {
                return 0;
            }
            return 1 + Depth(blocks[block.Dependencies[0].PredecessorId]);
        }
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_DependsOnlyOnEarlierBlocksOfSameProgram(DataScale scale)
    {
        //Arrange
        DataSet data = DataSets.Get(scale);
        Dictionary<int, ObservationBlock> blocks = data.ObservationBlocks.ToDictionary(b => b.Id);

        //Act
        IEnumerable<ObservationBlock> broken = data.ObservationBlocks.Where(
            b => b.Dependencies.Any(d => d.PredecessorId >= b.Id || blocks[d.PredecessorId].ProgramId != b.ProgramId)
        );
        List<int> invalid = broken.Select(b => b.Id).ToList();

        //Assert
        await Assert.That(invalid).IsEmpty();
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Generate_HasBlocksThatCannotBePlaced(DataScale scale)
    {
        //Arrange
        DataSet data = DataSets.Get(scale);
        IEnumerable<IGrouping<int, VisibilityWindow>> windowsByTarget = data.VisibilityWindows.GroupBy(w => w.TargetId);
        Dictionary<int, int> longestWindow = windowsByTarget.ToDictionary(
            keySelector: g => g.Key,
            elementSelector: g => g.Max(w => w.Interval.DurationMinutes)
        );
        List<ObservationBlock> pending = data.ObservationBlocks.Where(b => b.Status == ObservationBlockStatus.Pending).ToList();

        //Act
        bool neverVisible = pending.Exists(b => !longestWindow.ContainsKey(b.TargetId));
        bool longerThanWindows = pending.Exists(b => longestWindow.TryGetValue(b.TargetId, out int minutes) && b.DurationMinutes > minutes);
        bool noStart = pending.Exists(b => b.EarliestStart is not null && !data.Nights.Any(n => n.Start <= b.LatestStart && b.EarliestStart < n.End));
        bool noWeather = pending.Exists(b => data.WeatherForecastHours.All(w => w.CloudCover > b.MaxCloudCover || w.Seeing > b.MaxSeeing));

        //Assert
        await Assert.That(neverVisible).IsTrue();
        await Assert.That(longerThanWindows).IsTrue();
        await Assert.That(noStart).IsTrue();
        await Assert.That(noWeather).IsTrue();
    }
}