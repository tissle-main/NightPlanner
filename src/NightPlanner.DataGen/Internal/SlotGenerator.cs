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

    private static int GapAfter(Slot? previous, Telescope telescope, Instrument instrument, int targetId, IReadOnlyList<Target> targets)
    {
        if(previous is null)
        {
            return 0;
        }
        int changeOver = previous.Instrument.Id == instrument.Id ? 0 : telescope.ChangeOverMinutes;
        if(previous.TargetId == targetId)
        {
            return changeOver;
        }
        int slew = SlewTime.Minutes(DirectionOf(previous.TargetId), DirectionOf(targetId), telescope.SlewRateDegPerMin, telescope.SettleMinutes);
        return Math.Max(changeOver, slew);

        SkyDirection DirectionOf(int id)
        {
            Target target = targets[id - 1];
            return new SkyDirection(target.RightAscensionDeg, target.DeclinationDeg);
        }
    }
    private static void Fill(
        NightContext context,
        Telescope telescope,
        IReadOnlyList<Instrument> installed,
        IReadOnlyList<Target> targets,
        DataRandom random,
        List<Slot> slots
    )
    {
        Slot? previous = null;
        int cursor = 0;
        while(HasRoom())
        {
            Instrument instrument = random.Pick(installed);
            int duration = 5 * random.Between(4, 32);
            if(FindSlot(instrument, duration) is not Slot slot)
            {
                cursor += RetryMinutes;
                continue;
            }
            slots.Add(slot);
            previous = slot;
            cursor = (int)(slot.End - context.Night.Start).TotalMinutes + random.Between(0, 10);
        }

        bool HasRoom()
        {
            return cursor + MinSlotMinutes <= context.Minutes;
        }

        Slot? FindSlot(Instrument instrument, int duration)
        {
            //The target comes before the time: the start depends on how far the telescope has to turn.
            for(int attempt = 0; CanTry(attempt); attempt++)
            {
                VisibilityWindow window = random.Pick(context.Windows);
                int offset = cursor + GapAfter(previous, telescope, instrument, window.TargetId, targets);
                int available = Math.Min(duration, context.Minutes - offset);
                DateTimeOffset start = context.Night.Start.AddMinutes(offset);
                DateTimeOffset end = start.AddMinutes(available);
                if(!Covers(window, start, end, available))
                {
                    continue;
                }
                List<WeatherForecastHour> weather = context.Weather.Where(w => w.Start < end && start < w.End).ToList();
                if(weather.Exists(w => w.IsSiteClosed))
                {
                    continue;
                }
                return new Slot(
                    Context: context,
                    TelescopeId: telescope.Id,
                    Instrument: instrument,
                    TargetId: window.TargetId,
                    Start: start,
                    End: end,
                    MaxCloudCover: Math.Min(100m, weather.Max(w => w.CloudCover) + random.Between(5, 30)),
                    MaxSeeing: weather.Max(w => w.Seeing) + random.Between(10, 60) / 100m
                );
            }
            return null;
        }

        bool CanTry(int attempt)
        {
            return attempt < TargetAttempts && context.Windows.Count > 0;
        }

        static bool Covers(VisibilityWindow window, DateTimeOffset start, DateTimeOffset end, int minutes)
        {
            return minutes >= MinSlotMinutes && window.Start <= start && end <= window.End;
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
                Fill(context, telescope, installed, catalog.Targets, random, slots);
            }
        }
        return slots;
    }
}