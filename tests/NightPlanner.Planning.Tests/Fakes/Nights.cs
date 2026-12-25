using NightPlanner.Domain.Common;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class Nights
{
    public const int Imager = 1;
    public const int Spectrograph = 2;
    public const int Telescope = 1;
    public const int Target = 1;
    public const int DistantTarget = 2;
    public const int Program = 1;
    public const int ChangeOverMinutes = 15;
    public const double SlewRateDegPerMin = 10d;
    public const int SettleMinutes = 2;
    public const int Hours = 8;

    public static readonly DateTimeOffset Dusk = new(2026, 3, 14, 22, 0, 0, TimeSpan.Zero);
    public static readonly InstrumentSlot ImagerSlot = new(Telescope, Imager);
    public static readonly InstrumentSlot SpectrographSlot = new(Telescope, Spectrograph);

    public static DateTimeOffset At(int minute)
    {
        return Dusk.AddMinutes(minute);
    }
    public static WeatherForecastHour Hour(int index, decimal cloudCover = 10m, decimal seeing = 0.8m, decimal humidity = 40m, decimal windSpeed = 5m)
    {
        return new WeatherForecastHour(siteId: 1, Dusk.AddHours(index), cloudCover, seeing, humidity, windSpeed);
    }
    public static MoonHour MoonHour(
        int index,
        bool isUp = true,
        decimal illumination = 0m,
        double rightAscensionDeg = 10d,
        double declinationDeg = 20d
    )
    {
        return new MoonHour(siteId: 1, Dusk.AddHours(index), isUp, illumination, rightAscensionDeg, declinationDeg);
    }
    public static MaintenanceWindow Maintenance(int start, int end, int telescope = Telescope)
    {
        return new MaintenanceWindow(telescope, At(start), At(end));
    }
    public static PlanningBlock Block(
        int id,
        int duration = 60,
        int program = Program,
        string capability = "imaging",
        int target = Target,
        params PlanningDependency[] dependencies
    )
    {
        return new PlanningBlock(
            Id: id,
            ProgramId: program,
            TargetId: target,
            DurationMinutes: duration,
            RequiredCapabilities: [capability],
            MaxCloudCover: 30m,
            MaxSeeing: 1.2m,
            EarliestStart: null,
            LatestStart: null,
            SubmittedOn: new DateOnly(2026, 3, 14),
            Status: ObservationBlockStatus.Pending,
            Dependencies: dependencies
        );
    }
    public static PlanningSnapshot Snapshot(params PlanningBlock[] blocks)
    {
        //One telescope with an imager and a spectrograph, a clear night and a target visible all night.
        //The coordinates of the first two targets come from example 7 of the specification.
        PlanningInstrument imager = new(Imager, ["filter:R", "imaging"]);
        PlanningInstrument spectrograph = new(Spectrograph, ["slit:1.0", "slit:2.0", "spectroscopy"]);
        return new PlanningSnapshot(
            NightDate: new DateOnly(2026, 3, 14),
            Night: new TimeInterval(Dusk, Dusk.AddHours(Hours)),
            Now: Dusk.AddHours(-6),
            Telescopes: [new PlanningTelescope(Telescope, ChangeOverMinutes, SlewRateDegPerMin, SettleMinutes, [imager, spectrograph])],
            Targets: [new PlanningTarget(Target, 10d, 20d), new PlanningTarget(DistantTarget, 40d, 20d)],
            Weather: Enumerable.Range(0, Hours).Select(h => Hour(h)).ToList(),
            Moon: [],
            MaintenanceWindows: [],
            VisibilityWindows: [new VisibilityWindow(Target, nightId: 1, Dusk, Dusk.AddHours(Hours))],
            Programs: [new PlanningProgram(Program, ProgramCategory.B, RemainingMinutes: 6000)],
            Blocks: blocks
        );
    }
    public static PlanningSnapshot SnapshotOfBothTargets(params PlanningBlock[] blocks)
    {
        PlanningSnapshot snapshot = Snapshot(blocks);
        return snapshot with
        {
            VisibilityWindows = [..snapshot.VisibilityWindows, new VisibilityWindow(DistantTarget, nightId: 1, Dusk, Dusk.AddHours(Hours))],
        };
    }
    public static PlannedAssignment Assignment(PlanningBlock block, int start, InstrumentSlot? slot = null, int? duration = null)
    {
        return new PlannedAssignment(block, slot ?? ImagerSlot, start, start + (duration ?? block.DurationMinutes));
    }
    public static PlanState Plan(PlanningSnapshot snapshot, params PlannedAssignment[] assignments)
    {
        PlanState plan = new(new NightConditions(snapshot));
        foreach(PlannedAssignment assignment in assignments)
        {
            plan.Add(assignment);
        }
        return plan;
    }
    public static string Violations(PlanningSnapshot snapshot, params PlannedAssignment[] assignments)
    {
        IEnumerable<string> violations = RuleSet.Standard.Check(Plan(snapshot, assignments)).Select(
            v => v.ConflictsWith is int other ? $"{v.Rule}:{v.BlockId}-{other}" : $"{v.Rule}:{v.BlockId}"
        );
        return string.Join(' ', violations);
    }
}