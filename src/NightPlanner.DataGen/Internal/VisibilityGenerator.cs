using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Internal;

internal static class VisibilityGenerator
{
    private const int DayMinutes = 1440;
    private const int MinWindowMinutes = 30;
    private const int DailyShiftMinutes = 4;
    private const int MaxDeclinationDistance = 70;

    private static int Modulo(int value, int divisor)
    {
        return ((value % divisor) + divisor) % divisor;
    }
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