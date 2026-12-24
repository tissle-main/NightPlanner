using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Forecasting;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class Horizons
{
    public const int OtherProgram = 2;

    public static readonly DateOnly FirstNight = new(2026, 3, 14);

    public static DateTimeOffset At(int day, int minute)
    {
        return Nights.At((day * 24 * 60) + minute);
    }
    public static ForecastNight Night(
        int day,
        IReadOnlyList<PlanningBlock> blocks,
        IReadOnlyList<DraftAssignment>? published = null,
        bool clear = true
    )
    {
        //The night of the single-night tests, some days later. Both programs have category B and enough time.
        PlanningSnapshot snapshot = Nights.Snapshot(blocks.ToArray()) with
        {
            NightDate = FirstNight.AddDays(day),
            Night = new TimeInterval(At(day, 0), At(day, Nights.Hours * 60)),
            Weather = clear ? Enumerable.Range(day * 24, Nights.Hours).Select(h => Nights.Hour(h)).ToList() : [],
            VisibilityWindows = [new VisibilityWindow(Nights.Target, nightId: day + 1, At(day, 0), At(day, Nights.Hours * 60))],
            Programs =
            [
                new PlanningProgram(Nights.Program, ProgramCategory.B, RemainingMinutes: 6000),
                new PlanningProgram(OtherProgram, ProgramCategory.B, RemainingMinutes: 6000),
            ],
        };
        return new ForecastNight(SiteId: 1, snapshot, published);
    }
    public static ForecastInput Input(IReadOnlyList<ForecastNight> nights, bool fairness = false, params ForecastSeries[] series)
    {
        return new ForecastInput(
            From: nights.Min(n => n.Snapshot.NightDate),
            To: nights.Max(n => n.Snapshot.NightDate),
            Now: Nights.Dusk.AddHours(-6),
            Fairness: fairness,
            Strategy: PlanningStrategies.Default,
            Nights: nights,
            Programs:
            [
                new ForecastProgram(Nights.Program, AllocatedMinutes: 1000),
                new ForecastProgram(OtherProgram, AllocatedMinutes: 1000),
            ],
            Series: series
        );
    }
    public static string Describe(IEnumerable<ForecastNightPlan> plans)
    {
        //New assignments as "day:block", in the order of the nights.
        return string.Join(' ', plans.SelectMany(
            p => p.Added.Select(a => FormattableString.Invariant($"{p.NightDate.DayNumber - FirstNight.DayNumber}:{a.BlockId}"))
        ));
    }
}