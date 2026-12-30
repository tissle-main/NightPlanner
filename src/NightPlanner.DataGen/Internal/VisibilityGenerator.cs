using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates visibility windows of the targets.</summary>
internal static class VisibilityGenerator
{
    /// <summary>Number of minutes in a day.</summary>
    private const int DayMinutes = 1440;

    /// <summary>Shortest window that is kept, in minutes.</summary>
    private const int MinWindowMinutes = 30;

    /// <summary>How much earlier a target rises every day, in minutes.</summary>
    private const int DailyShiftMinutes = 4;

    /// <summary>Largest distance between the latitude of a site and the declination of a visible target, in degrees.</summary>
    private const int MaxDeclinationDistance = 70;

    /// <summary>Returns a remainder that is never negative.</summary>
    /// <param name="value">Dividend.</param>
    /// <param name="divisor">Divisor, a positive number.</param>
    /// <returns>The remainder, from zero up to the divisor, exclusive.</returns>
    private static int Modulo(int value, int divisor)
    {
        return ((value % divisor) + divisor) % divisor;
    }

    /// <summary>Adds visibility windows to every night.</summary>
    /// <param name="schedule">Generated nights.</param>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <param name="seed">Number that determines the generated values.</param>
    public static void Generate(NightSchedule schedule, Catalog catalog, ulong seed)
    {
        DataRandom random = new(seed, "visibility");
        int[] shortHalfWidths = catalog.Targets.Select(_ => random.Between(30, 60)).ToArray();
        foreach(NightContext context in schedule.Nights)
        {
            int latitude = catalog.SiteProfiles[context.SiteIndex].Latitude;
            foreach(Target target in catalog.Targets)
            {
                int distance = Math.Abs((int)target.DeclinationDeg - latitude);
                if(IsHidden(target, distance))
                {
                    continue;
                }
                int halfWidth = 330 - distance * 3;
                if(catalog.ShortVisible.Contains(target.Id))
                {
                    halfWidth = shortHalfWidths[target.Id - 1];
                }
                int transit = (int)(target.RightAscensionDeg * 100d) * DayMinutes / 36_000;
                int centre = Modulo(transit - DailyShiftMinutes * context.Index - 97 * context.SiteIndex, DayMinutes);

                int start = 0;
                int end = 0;
                foreach(int candidate in (ReadOnlySpan<int>)[centre, centre - DayMinutes])
                {
                    int from = Math.Max(0, candidate - halfWidth);
                    int to = Math.Min(context.Minutes, candidate + halfWidth);
                    if(IsLonger(from, to, start, end))
                    {
                        (start, end) = (from, to);
                    }
                }
                if(IsLongEnough(start, end))
                {
                    Night night = context.Night;
                    context.Windows.Add(new VisibilityWindow(target.Id, night.Id, night.Start.AddMinutes(start), night.Start.AddMinutes(end)));
                }
            }
        }

        bool IsHidden(Target target, int distance)
        {
            return catalog.NeverVisible.Contains(target.Id) || distance > MaxDeclinationDistance;
        }

        static bool IsLonger(int from, int to, int start, int end)
        {
            return to - from > end - start;
        }

        static bool IsLongEnough(int start, int end)
        {
            return end - start >= MinWindowMinutes;
        }
    }
}