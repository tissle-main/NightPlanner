using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Scoring;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class NightConditions(PlanningSnapshot snapshot)
{
    private readonly Dictionary<int, PlanningTelescope> telescopes = snapshot.Telescopes.ToDictionary(t => t.Id);
    private readonly Dictionary<int, SkyDirection> directions = snapshot.Targets.ToDictionary(
        keySelector: t => t.Id,
        elementSelector: t => new SkyDirection(t.RightAscensionDeg, t.DeclinationDeg)
    );
    private readonly Dictionary<int, PlanningProgram> programs = snapshot.Programs.ToDictionary(p => p.Id);
    private readonly ILookup<int, VisibilityWindow> visibility = snapshot.VisibilityWindows.ToLookup(w => w.TargetId);
    private readonly Dictionary<DateTimeOffset, MoonHour> moon = snapshot.Moon.ToDictionary(m => m.Start);
    private readonly ILookup<int, MaintenanceWindow> maintenance = snapshot.MaintenanceWindows.ToLookup(w => w.TelescopeId);

    public PlanningSnapshot Snapshot { get; } = snapshot;
    public int NightMinutes { get; } = snapshot.Night.DurationMinutes;
    public IReadOnlyList<WeatherForecastHour> Weather { get; } = snapshot.Weather.OrderBy(w => w.Start).ToList();
    public IReadOnlyList<InstrumentSlot> Slots { get; } = snapshot.Telescopes.SelectMany(
        collectionSelector: t => t.InstalledInstruments,
        resultSelector: static InstrumentSlot(PlanningTelescope telescope, PlanningInstrument instrument) =>
        {
            return new InstrumentSlot(telescope.Id, instrument.Id);
        }
    ).OrderBy(s => s.TelescopeId).ThenBy(s => s.InstrumentId).ToList();

    private int BaseScoreOf(PlanningBlock block)
    {
        //A target of opportunity does not count towards the value of the plan.
        if(block.ProgramId is not int programId)
        {
            return 0;
        }
        return ObservationScore.Of(Program(programId).Category, block.IsTimeCritical, block.SubmittedOn, Snapshot.NightDate);
    }
    public int MinuteOf(DateTimeOffset time)
    {
        //Minutes from the start of the night. A moment inside a minute counts as the next one: nothing can start in the past.
        return (int)Math.Ceiling((time - Snapshot.Night.Start).TotalMinutes);
    }
    public DateTimeOffset TimeOf(int minute)
    {
        return Snapshot.Night.Start.AddMinutes(minute);
    }
    public int ChangeOverMinutesOf(int telescopeId)
    {
        //A manual change can name a telescope of another site; rule I5 rejects such an assignment.
        return this.telescopes.GetValueOrDefault(telescopeId)?.ChangeOverMinutes ?? 0;
    }
    public int SlewMinutesOf(int telescopeId, int fromTargetId, int toTargetId)
    {
        if(fromTargetId == toTargetId)
        {
            return 0;
        }
        if(!this.telescopes.TryGetValue(telescopeId, out PlanningTelescope? telescope))
        {
            return 0;
        }
        return SlewTime.Minutes(
            from: this.directions[fromTargetId],
            to: this.directions[toTargetId],
            slewRateDegPerMin: telescope.SlewRateDegPerMin,
            settleMinutes: telescope.SettleMinutes
        );
    }
    public PlanningProgram Program(int id)
    {
        return this.programs[id];
    }
    public PlanningInstrument? FindInstalled(InstrumentSlot slot)
    {
        return this.telescopes.GetValueOrDefault(slot.TelescopeId)?.InstalledInstruments.FirstOrDefault(i => i.Id == slot.InstrumentId);
    }
    public int ScoreOf(PlanningBlock block)
    {
        //The bonus only changes which blocks are preferred; the value of the plan is counted without it.
        return BaseScoreOf(block) + (block.ProgramId is int programId ? Program(programId).FairnessBonus : 0);
    }
    public int ValueOf(PlanningBlock block)
    {
        //Score-minutes instead of score-hours keep comparisons exact.
        return ScoreOf(block) * block.DurationMinutes;
    }
    public decimal PlanValueOf(IEnumerable<PlannedAssignment> assignments)
    {
        return ObservationScore.PlanValue(assignments.Select(a => (BaseScoreOf(a.Block), a.Block.DurationMinutes)));
    }
    public DraftAssignment ToDraft(PlannedAssignment assignment)
    {
        return new DraftAssignment(
            BlockId: assignment.Block.Id,
            TelescopeId: assignment.Slot.TelescopeId,
            InstrumentId: assignment.Slot.InstrumentId,
            Start: TimeOf(assignment.Start),
            End: TimeOf(assignment.End)
        );
    }
    public IEnumerable<VisibilityWindow> VisibilityOf(int targetId)
    {
        return this.visibility[targetId];
    }
    public SkyDirection DirectionOf(int targetId)
    {
        return this.directions[targetId];
    }
    public MoonHour? MoonAt(DateTimeOffset hour)
    {
        return this.moon.GetValueOrDefault(hour);
    }
    public IEnumerable<MaintenanceWindow> MaintenanceOf(int telescopeId)
    {
        return this.maintenance[telescopeId];
    }
}