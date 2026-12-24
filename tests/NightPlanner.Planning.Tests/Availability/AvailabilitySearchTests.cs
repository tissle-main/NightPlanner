using System.Globalization;
using CsCheck;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Availability;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Availability;

public sealed class AvailabilitySearchTests
{
    #region Static
    private static readonly Gen<AvailabilityRequest> Requests = Gen.Select(
        gen1: Gen.Int[1, 90],
        gen2: Gen.Int[-60, 200],
        gen3: Gen.Int[1, 300],
        gen4: Gen.Int[0, 2],
        gen5: Gen.Int[0, 60],
        gen6: Gen.Int[0, 3]
    ).Select(
        selector: static AvailabilityRequest(int duration, int from, int length, int capability, int cloud, int target) =>
        {
            string[] required = capability switch
            {
                0 => [],
                1 => ["imaging"],
                _ => ["spectroscopy"],
            };
            return Request(duration, from, from + length, required) with
            {
                MaxCloudCover = cloud < 20 ? null : cloud,
                MaxSeeing = cloud % 2 == 0 ? null : 1m,
                TargetId = target == 0 ? null : target,
            };
        }
    );
    private static readonly Gen<(PublishedNight, AvailabilityRequest)> Cases = Gen.Select(
        gen1: RandomNights.Snapshots,
        gen2: Gen.Int[-30, 150],
        gen3: Requests
    ).Select(
        selector: static (PublishedNight, AvailabilityRequest)(PlanningSnapshot snapshot, int now, AvailabilityRequest request) =>
        {
            //The oracle expects blocks that are not published yet, and the search does not look at them.
            PublishedNight night = Opportunities.BuildAndPublish(snapshot, now);
            return (new PublishedNight(snapshot with { Now = Nights.At(now) }, night.Assignments), request);
        }
    );

    private static AvailabilityRequest Request(int duration, int from = 0, int to = Nights.Hours * 60, params string[] capabilities)
    {
        return new AvailabilityRequest(
            From: Nights.At(from),
            To: Nights.At(to),
            MinDurationMinutes: duration,
            RequiredCapabilities: capabilities,
            MaxCloudCover: null,
            MaxSeeing: null,
            TargetId: null
        );
    }
    private static AvailabilityRequest ImagingRequest(int duration, int from = 0, int to = Nights.Hours * 60)
    {
        return Request(duration, from, to, "imaging");
    }
    private static PublishedNight Night(params (int Start, int End, int Instrument)[] occupied)
    {
        IEnumerable<DraftAssignment> assignments = occupied.Index().Select(
            o => new DraftAssignment(o.Index + 1, Nights.Telescope, o.Item.Instrument, Nights.At(o.Item.Start), Nights.At(o.Item.End))
        );
        return new PublishedNight(Nights.Snapshot(), assignments.ToList());
    }
    private static PublishedNight WithWeather(params WeatherForecastHour[] hours)
    {
        PublishedNight night = Night();
        return night with
        {
            Snapshot = night.Snapshot with
            {
                Weather = hours,
            },
        };
    }
    private static string Find(PublishedNight night, AvailabilityRequest request)
    {
        IEnumerable<string> found = AvailabilitySearch.Find(night, request).Select(
            f => string.Create(CultureInfo.InvariantCulture, $"T{f.TelescopeId}/{f.InstrumentId} {f.Start:HH:mm}-{f.End:HH:mm}")
        );
        return string.Join(", ", found);
    }
    private static List<(int InstrumentId, DateTimeOffset Start)> StartsOf(FreeInterval interval, int duration)
    {
        int count = (int)(interval.End - interval.Start).TotalMinutes - duration + 1;
        return Enumerable.Range(0, count).Select(m => (interval.InstrumentId, interval.Start.AddMinutes(m))).ToList();
    }
    #endregion

    #region Instance
    [Test]
    public async Task Find_ReturnsMaximalGaps_AcrossMidnight()
    {
        //Arrange
        PublishedNight night = Night((30, 60, Nights.Imager), (60, 100, Nights.Imager), (160, 420, Nights.Imager));

        //Act
        string found = Find(night, ImagingRequest(30));

        //Assert: the blocks that touch leave no gap between them.
        await Assert.That(found).IsEqualTo("T1/1 22:00-22:30, T1/1 23:40-00:40, T1/1 05:00-06:00");
    }

    [Test]
    [Arguments(60, "T1/1 23:00-00:00")]
    [Arguments(61, "")]
    public async Task Find_KeepsGap_OnlyWhenDurationFits(int duration, string expected)
    {
        //Arrange
        PublishedNight night = Night((0, 60, Nights.Imager), (120, 480, Nights.Imager));

        //Act
        string found = Find(night, ImagingRequest(duration));

        //Assert
        await Assert.That(found).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_IgnoresChangeOver()
    {
        //Arrange: 10 free minutes after a block of the other instrument, while the change takes 15.
        PublishedNight night = Night((0, 60, Nights.Spectrograph), (70, 480, Nights.Spectrograph));

        //Act
        string found = Find(night, ImagingRequest(10));

        //Assert
        await Assert.That(found).IsEqualTo("T1/1 23:00-23:10");
    }

    [Test]
    public async Task Find_SortsByStart_ThenTelescope_ThenInstrument()
    {
        //Arrange
        PublishedNight night = Night((0, 60, Nights.Imager));
        PlanningTelescope second = new(2, ChangeOverMinutes: 0, SlewRateDegPerMin: 1d, SettleMinutes: 0, [new PlanningInstrument(3, ["imaging"])]);
        PlanningTelescope third = second with
        {
            Id = 3,
            InstalledInstruments = [new PlanningInstrument(4, ["imaging"])],
        };
        PublishedNight extended = night with
        {
            Snapshot = night.Snapshot with
            {
                Telescopes = [third, second, ..night.Snapshot.Telescopes],
            },
        };

        //Act
        string found = Find(extended, Request(60));

        //Assert
        await Assert.That(found).IsEqualTo("T2/3 22:00-06:00, T3/4 22:00-06:00, T1/1 23:00-06:00, T1/2 23:00-06:00");
    }

    [Test]
    [Arguments("slit:1.0", "T1/2 22:00-06:00")]
    [Arguments("polarimetry", "")]
    public async Task Find_UsesInstrumentsWithCapabilities(string capability, string expected)
    {
        //Act
        string found = Find(Night(), Request(60, 0, 480, capability));

        //Assert
        await Assert.That(found).IsEqualTo(expected);
    }

    [Test]
    [Arguments(-600, 1_000, "T1/1 22:00-06:00")]
    [Arguments(30, 90, "T1/1 22:30-23:30")]
    [Arguments(30, 89, "")]
    [Arguments(-60, 60, "T1/1 22:00-23:00")]
    [Arguments(-60, 0, "")]
    public async Task Find_StaysInsideRangeAndNight(int from, int to, string expected)
    {
        //Act
        string found = Find(Night(), ImagingRequest(60, from, to));

        //Assert
        await Assert.That(found).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_StartsNotEarlierThanNow()
    {
        //Arrange: a moment inside a minute counts as the next one.
        PublishedNight night = Night();
        PublishedNight running = night with
        {
            Snapshot = night.Snapshot with
            {
                Now = Nights.At(90).AddSeconds(1),
            },
        };

        //Act
        string found = Find(running, ImagingRequest(60));

        //Assert
        await Assert.That(found).IsEqualTo("T1/1 23:31-06:00");
    }

    [Test]
    public async Task Find_SkipsClosedHours_AndHoursWithoutForecast()
    {
        //Arrange: no forecast for the hours 2 and 5-7; the site is closed by humidity in the hour 3.
        PublishedNight night = WithWeather(Nights.Hour(4), Nights.Hour(0), Nights.Hour(1), Nights.Hour(3, humidity: 86m));

        //Act
        string found = Find(night, ImagingRequest(60));
        string closed = Find(WithWeather(), ImagingRequest(1));

        //Assert
        await Assert.That(found).IsEqualTo("T1/1 22:00-00:00, T1/1 02:00-03:00");
        await Assert.That(closed).IsEqualTo("");
    }

    [Test]
    public async Task Find_AppliesWeatherLimits_OnlyWhenGiven()
    {
        //Arrange
        PublishedNight night = WithWeather(Nights.Hour(0, cloudCover: 100m), Nights.Hour(1), Nights.Hour(2, seeing: 5m));

        //Act
        string unlimited = Find(night, ImagingRequest(60));
        string clear = Find(night, ImagingRequest(60) with { MaxCloudCover = 10m });
        string sharp = Find(night, ImagingRequest(60) with { MaxSeeing = 0.8m });

        //Assert
        await Assert.That(unlimited).IsEqualTo("T1/1 22:00-01:00");
        await Assert.That(clear).IsEqualTo("T1/1 23:00-01:00");
        await Assert.That(sharp).IsEqualTo("T1/1 22:00-00:00");
    }

    [Test]
    public async Task Find_StaysInsideVisibilityWindows_OfTarget()
    {
        //Arrange: the second window is exactly as long as requested, and the last one is a minute shorter.
        PublishedNight night = Night((20, 40, Nights.Imager));
        VisibilityWindow[] windows = [Window(0, 120), Window(180, 240), Window(300, 359)];
        PublishedNight visible = night with
        {
            Snapshot = night.Snapshot with
            {
                VisibilityWindows = windows,
            },
        };

        //Act
        string found = Find(visible, ImagingRequest(60) with { TargetId = Nights.Target });
        string other = Find(visible, ImagingRequest(60) with { TargetId = Nights.Target + 1 });

        //Assert
        await Assert.That(found).IsEqualTo("T1/1 22:40-00:00, T1/1 01:00-02:00");
        await Assert.That(other).IsEqualTo("");

        static VisibilityWindow Window(int start, int end)
        {
            return new VisibilityWindow(Nights.Target, nightId: 1, Nights.At(start), Nights.At(end));
        }
    }

    [Test]
    public void Find_CoversSameStarts_AsMinuteByMinuteSearch()
    {
        //Act //Assert
        Cases.Sample(
            predicate: static bool(PublishedNight night, AvailabilityRequest request) =>
            {
                IEnumerable<FreeInterval> found = AvailabilitySearch.Find(night, request);
                IEnumerable<(int, DateTimeOffset)> starts = found.SelectMany(f => StartsOf(f, request.MinDurationMinutes));
                return starts.Order().SequenceEqual(AvailabilityOracle.FindStarts(night, request).Order());
            },
            iter: 2_000
        );
    }

    [Test]
    public void Find_ReturnsMaximalIntervals()
    {
        //Act //Assert: a longer interval would have one more possible start on one of its sides.
        Cases.Sample(
            predicate: static bool(PublishedNight night, AvailabilityRequest request) =>
            {
                AvailabilityRequest anyTarget = request with
                {
                    TargetId = null,
                };
                HashSet<(int, DateTimeOffset)> possible = AvailabilityOracle.FindStarts(night, anyTarget).ToHashSet();
                return AvailabilitySearch.Find(night, anyTarget).All(IsMaximal);

                bool IsMaximal(FreeInterval interval)
                {
                    DateTimeOffset after = interval.End.AddMinutes(1 - request.MinDurationMinutes);
                    return !possible.Contains((interval.InstrumentId, interval.Start.AddMinutes(-1)))
                        && !possible.Contains((interval.InstrumentId, after));
                }
            },
            iter: 2_000
        );
    }
    #endregion
}