using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Scoring;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Conditions of a night prepared for fast lookups.</summary>
/// <param name="snapshot">Data the conditions were made from.</param>
/// <remarks>Times inside the planning are whole minutes from the start of the night.</remarks>
internal sealed class NightConditions(PlanningSnapshot snapshot)
{
    /// <summary>Telescopes by identifier.</summary>
    private readonly Dictionary<int, PlanningTelescope> telescopes = snapshot.Telescopes.ToDictionary(t => t.Id);

    /// <summary>Directions to the targets by target identifier.</summary>
    private readonly Dictionary<int, SkyDirection> directions = snapshot.Targets.ToDictionary(
        keySelector: t => t.Id,
        elementSelector: t => new SkyDirection(t.RightAscensionDeg, t.DeclinationDeg)
    );

    /// <summary>Programs by identifier.</summary>
    private readonly Dictionary<int, PlanningProgram> programs = snapshot.Programs.ToDictionary(p => p.Id);

    /// <summary>Visibility windows by target.</summary>
    private readonly ILookup<int, VisibilityWindow> visibility = snapshot.VisibilityWindows.ToLookup(w => w.TargetId);

    /// <summary>Data about the Moon by the start of the hour.</summary>
    private readonly Dictionary<DateTimeOffset, MoonHour> moon = snapshot.Moon.ToDictionary(m => m.Start);

    /// <summary>Maintenance windows by telescope.</summary>
    private readonly ILookup<int, MaintenanceWindow> maintenance = snapshot.MaintenanceWindows.ToLookup(w => w.TelescopeId);

    /// <summary>Data the conditions were made from.</summary>
    public PlanningSnapshot Snapshot { get; } = snapshot;

    /// <summary>Length of the night, in minutes.</summary>
    public int NightMinutes { get; } = snapshot.Night.DurationMinutes;

    /// <summary>Forecast ordered by time.</summary>
    public IReadOnlyList<WeatherForecastHour> Weather { get; } = snapshot.Weather.OrderBy(w => w.Start).ToList();

    /// <summary>Installed instruments, ordered by telescope and instrument.</summary>
    public IReadOnlyList<InstrumentSlot> Slots { get; } = snapshot.Telescopes.SelectMany(
        collectionSelector: t => t.InstalledInstruments,
        resultSelector: static InstrumentSlot(PlanningTelescope telescope, PlanningInstrument instrument) =>
        {
            return new InstrumentSlot(telescope.Id, instrument.Id);
        }
    ).OrderBy(s => s.TelescopeId).ThenBy(s => s.InstrumentId).ToList();

    /// <summary>Returns the score of a block without the fairness bonus.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The score of a block without the fairness bonus.</returns>
    private int BaseScoreOf(PlanningBlock block)
    {
        //A target of opportunity does not count towards the value of the plan.
        if(block.ProgramId is not int programId)
        {
            return 0;
        }
        return ObservationScore.Of(Program(programId).Category, block.IsTimeCritical, block.SubmittedOn, Snapshot.NightDate);
    }

    /// <summary>Converts a moment to a minute of the night, rounding up.</summary>
    /// <param name="time">Moment to convert, UTC.</param>
    /// <returns>The minute, counted from the start of the night.</returns>
    public int MinuteOf(DateTimeOffset time)
    {
        //Minutes from the start of the night. A moment inside a minute counts as the next one: nothing can start in the past.
        return (int)Math.Ceiling((time - Snapshot.Night.Start).TotalMinutes);
    }

    /// <summary>Converts a minute of the night to a moment.</summary>
    /// <param name="minute">Minute from the start of the night.</param>
    /// <returns>The moment, UTC.</returns>
    public DateTimeOffset TimeOf(int minute)
    {
        return Snapshot.Night.Start.AddMinutes(minute);
    }

    /// <summary>Returns the time to change the instrument, or zero for an unknown telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>The time to change the instrument, or zero for an unknown telescope.</returns>
    public int ChangeOverMinutesOf(int telescopeId)
    {
        //A manual change can name a telescope of another site; the rule about installed instruments rejects such an assignment.
        return this.telescopes.GetValueOrDefault(telescopeId)?.ChangeOverMinutes ?? 0;
    }

    /// <summary>Returns the time to turn from one target to another, or zero when nothing has to move.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="fromTargetId">Target to turn from.</param>
    /// <param name="toTargetId">Target to turn to.</param>
    /// <returns>The time to turn from one target to another, or zero when nothing has to move.</returns>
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

    /// <summary>Returns the program with this identifier.</summary>
    /// <param name="id">Identifier of the program.</param>
    /// <returns>The program with this identifier.</returns>
    public PlanningProgram Program(int id)
    {
        return this.programs[id];
    }

    /// <summary>Returns the instrument of the slot, or null when it is not installed.</summary>
    /// <param name="slot">Telescope with the instrument to find.</param>
    /// <returns>The instrument of the slot, or null when it is not installed.</returns>
    public PlanningInstrument? FindInstalled(InstrumentSlot slot)
    {
        return this.telescopes.GetValueOrDefault(slot.TelescopeId)?.InstalledInstruments.FirstOrDefault(i => i.Id == slot.InstrumentId);
    }

    /// <summary>Returns the score used to choose between blocks, with the fairness bonus.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The score used to choose between blocks, with the fairness bonus.</returns>
    public int ScoreOf(PlanningBlock block)
    {
        //The bonus only changes which blocks are preferred; the value of the plan is counted without it.
        return BaseScoreOf(block) + (block.ProgramId is int programId ? Program(programId).FairnessBonus : 0);
    }

    /// <summary>Returns the score multiplied by the duration, in score-minutes.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The score multiplied by the duration, in score-minutes.</returns>
    public int ValueOf(PlanningBlock block)
    {
        //Score-minutes instead of score-hours keep comparisons exact.
        return ScoreOf(block) * block.DurationMinutes;
    }

    /// <summary>Returns the value of a plan with these assignments.</summary>
    /// <param name="assignments">Assignments of the plan.</param>
    /// <returns>The value of a plan with these assignments.</returns>
    public decimal PlanValueOf(IEnumerable<PlannedAssignment> assignments)
    {
        return ObservationScore.PlanValue(assignments.Select(a => (BaseScoreOf(a.Block), a.Block.DurationMinutes)));
    }

    /// <summary>Converts an assignment from minutes of the night to moments.</summary>
    /// <param name="assignment">Assignment to convert.</param>
    /// <returns>The assignment with its time in UTC.</returns>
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

    /// <summary>Returns the visibility windows of the target.</summary>
    /// <param name="targetId">Identifier of the target.</param>
    /// <returns>The visibility windows of the target.</returns>
    public IEnumerable<VisibilityWindow> VisibilityOf(int targetId)
    {
        return this.visibility[targetId];
    }

    /// <summary>Returns the direction to the target.</summary>
    /// <param name="targetId">Identifier of the target.</param>
    /// <returns>The direction to the target.</returns>
    public SkyDirection DirectionOf(int targetId)
    {
        return this.directions[targetId];
    }

    /// <summary>Returns the data about the Moon for the hour, or null when there is none.</summary>
    /// <param name="hour">Start of the hour, UTC.</param>
    /// <returns>The data about the Moon for the hour, or null when there is none.</returns>
    public MoonHour? MoonAt(DateTimeOffset hour)
    {
        return this.moon.GetValueOrDefault(hour);
    }

    /// <summary>Returns the maintenance windows of the telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>The maintenance windows of the telescope.</returns>
    public IEnumerable<MaintenanceWindow> MaintenanceOf(int telescopeId)
    {
        return this.maintenance[telescopeId];
    }
}