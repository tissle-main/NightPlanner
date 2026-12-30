using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates maintenance windows of the telescopes.</summary>
internal static class MaintenanceGenerator
{
    /// <summary>Probability of a window for a telescope and a night, in percent.</summary>
    private const int ChancePercent = 5;

    /// <summary>Shortest window, in hours.</summary>
    private const int MinHours = 2;

    /// <summary>Longest window, in hours.</summary>
    private const int MaxHours = 6;

    /// <summary>Generates windows that do not overlap the planned observations.</summary>
    /// <param name="profile">Amounts of data to generate.</param>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <param name="schedule">Generated nights.</param>
    /// <param name="slots">Planned observations that must not be disturbed.</param>
    /// <param name="seed">Number that determines the generated values.</param>
    /// <returns>The generated maintenance windows.</returns>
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