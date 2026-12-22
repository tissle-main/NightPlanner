using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

internal static class SlotGenerator
{
    private const int MinSlotMinutes = 20;
    private const int TargetAttempts = 40;
    private const int RetryMinutes = 30;

    private static void Fill(NightContext context, Telescope telescope, IReadOnlyList<Instrument> installed, DataRandom random, List<Slot> slots)
    {
        Instrument? previous = null;
        int cursor = 0;
        while(HasRoom())
        {
            Instrument instrument = random.Pick(installed);
            int offset = cursor;
            if(ChangesInstrument(previous, instrument))
            {
                offset += telescope.ChangeOverMinutes;
            }
            int duration = Math.Min(5 * random.Between(4, 32), context.Minutes - offset);
            if(duration < MinSlotMinutes)
            {
                break;
            }
            DateTimeOffset start = context.Night.Start.AddMinutes(offset);
            DateTimeOffset end = start.AddMinutes(duration);
            List<WeatherForecastHour> weather = context.Weather.Where(w => w.Start < end && start < w.End).ToList();
            int? targetId = weather.Exists(w => w.IsSiteClosed) ? null : PickTarget(context.Windows, start, end, random);
            if(targetId is null)
            {
                cursor += RetryMinutes;
                continue;
            }
            decimal maxCloudCover = Math.Min(100m, weather.Max(w => w.CloudCover) + random.Between(5, 30));
            decimal maxSeeing = weather.Max(w => w.Seeing) + random.Between(10, 60) / 100m;
            Slot slot = new(
                Context: context,
                TelescopeId: telescope.Id,
                Instrument: instrument,
                TargetId: targetId.Value,
                Start: start,
                End: end,
                MaxCloudCover: maxCloudCover,
                MaxSeeing: maxSeeing
            );
            slots.Add(slot);
            previous = instrument;
            cursor = offset + duration + random.Between(0, 10);
        }

        bool HasRoom()
        {
            return cursor + MinSlotMinutes <= context.Minutes;
        }

        static bool ChangesInstrument(Instrument? previous, Instrument next)
        {
            return previous is not null && previous.Id != next.Id;
        }
    }
    private static int? PickTarget(List<VisibilityWindow> windows, DateTimeOffset start, DateTimeOffset end, DataRandom random)
    {
        for(int attempt = 0; CanTry(attempt); attempt++)
        {
            VisibilityWindow window = random.Pick(windows);
            if(Covers(window))
            {
                return window.TargetId;
            }
        }
        return null;

        bool CanTry(int attempt)
        {
            return attempt < TargetAttempts && windows.Count > 0;
        }

        bool Covers(VisibilityWindow window)
        {
            return window.Start <= start && end <= window.End;
        }
    }
    public static List<Slot> Generate(Catalog catalog, NightSchedule schedule, ulong seed)
    {
        DataRandom random = new(seed, "slots");
        List<Slot> slots = [];
        foreach(NightContext context in schedule.Nights)
        {
            if(context.Stage == PlanStage.Unplanned)
            {
                continue;
            }
            foreach(Telescope telescope in catalog.Telescopes.Where(t => t.SiteId == context.Night.SiteId))
            {
                IEnumerable<InstrumentInstallation> installations = context.Night.Installations.Where(i => i.TelescopeId == telescope.Id);
                List<Instrument> installed = installations.Select(i => catalog.Instruments[i.InstrumentId - 1]).ToList();
                Fill(context, telescope, installed, random, slots);
            }
        }
        return slots;
    }
}