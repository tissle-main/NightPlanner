using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

internal static class MaintenanceGenerator
{
    private const int ChancePercent = 5;
    private const int MinHours = 2;
    private const int MaxHours = 6;

    public static List<MaintenanceWindow> Generate(
        ScaleProfile profile,
        Catalog catalog,
        NightSchedule schedule,
        IReadOnlyList<Slot> slots,
        ulong seed
    )
    {
        //A stream of its own, so that the windows do not change the rest of the data.
        DataRandom random = new(seed, "maintenance");
        ILookup<int, TimeInterval> occupied = slots.ToLookup(s => s.TelescopeId, s => new TimeInterval(s.Start, s.End));
        List<MaintenanceWindow> windows = [];
        foreach(NightContext context in schedule.Nights.Where(n => n.Index >= profile.PastNights))
        {
            foreach(Telescope telescope in catalog.Telescopes.Where(t => t.SiteId == context.Night.SiteId))
            {
                DateTimeOffset start = context.Night.Start.AddMinutes(random.Next(context.Minutes));
                MaintenanceWindow window = new(telescope.Id, start, start.AddHours(random.Between(MinHours, MaxHours)));
                if(IsKept(window, context.Index))
                {
                    windows.Add(window);
                }
            }
        }
        return windows;

        bool IsKept(MaintenanceWindow window, int nightIndex)
        {
            //The night before the last one always has maintenance, so that even the smallest data set shows it.
            bool chosen = random.Chance(ChancePercent) || nightIndex == profile.Nights - 2;
            return chosen && !occupied[window.TelescopeId].Any(window.Interval.Overlaps);
        }
    }
}