using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class PlanOracle
{
    private static bool IsVisible(PlanningSnapshot snapshot, PlanningBlock block, DraftAssignment assignment)
    {
        return snapshot.VisibilityWindows.Any(w => w.TargetId == block.TargetId && w.Start <= assignment.Start && assignment.End <= w.End);
    }
    private static bool FollowsPredecessors(PlanningBlock block, DraftAssignment assignment, IReadOnlyList<DraftAssignment> others)
    {
        return block.Dependencies.All(d =>
        {
            DraftAssignment? predecessor = others.SingleOrDefault(o => o.BlockId == d.PredecessorId);
            bool afterCompleted = d.PredecessorCompletedAt?.AddMinutes(d.LagMinutes) <= assignment.Start;
            return afterCompleted || predecessor?.End.AddMinutes(d.LagMinutes) <= assignment.Start;
        });
    }
    private static bool IsOpportunity(PlanningSnapshot snapshot, DraftAssignment assignment)
    {
        return snapshot.Blocks.Single(b => b.Id == assignment.BlockId).ProgramId is null;
    }
    private static bool NeedsNoGap(
        PlanningSnapshot snapshot,
        DraftAssignment assignment,
        DraftAssignment other,
        IReadOnlyList<DraftAssignment> others
    )
    {
        if(EitherIsOpportunity())
        {
            return true;
        }
        return others.Any(o => o.TelescopeId == assignment.TelescopeId && IsOpportunity(snapshot, o) && IsBetween(o));

        bool EitherIsOpportunity()
        {
            return IsOpportunity(snapshot, assignment) || IsOpportunity(snapshot, other);
        }

        bool IsBetween(DraftAssignment middle)
        {
            bool after = other.End <= middle.Start && middle.End <= assignment.Start;
            bool before = assignment.End <= middle.Start && middle.End <= other.Start;
            return after || before;
        }
    }
    private static bool FitsBeside(
        PlanningSnapshot snapshot,
        DraftAssignment assignment,
        DraftAssignment other,
        IReadOnlyList<DraftAssignment> others
    )
    {
        int gap = 0;
        if(other.TelescopeId == assignment.TelescopeId)
        {
            int changeOver = snapshot.Telescopes.Single(t => t.Id == assignment.TelescopeId).ChangeOverMinutes;
            bool noGap = other.InstrumentId == assignment.InstrumentId || NeedsNoGap(snapshot, assignment, other, others);
            gap = noGap ? 0 : changeOver;
        }
        else if(other.InstrumentId != assignment.InstrumentId)
        {
            return true;
        }
        return other.End.AddMinutes(gap) <= assignment.Start || assignment.End.AddMinutes(gap) <= other.Start;
    }

    private static bool IsInTime(PlanningSnapshot snapshot, PlanningBlock block, DraftAssignment assignment)
    {
        bool startsInTime = block.EarliestStart is null || (block.EarliestStart <= assignment.Start && assignment.Start <= block.LatestStart);
        bool lastsAsRequired = (assignment.End - assignment.Start).TotalMinutes == block.DurationMinutes;
        bool insideNight = snapshot.Night.Start <= assignment.Start && assignment.End <= snapshot.Night.End;
        return assignment.Start >= snapshot.Now && lastsAsRequired && insideNight && startsInTime;
    }
    private static bool FitsQuota(PlanningSnapshot snapshot, PlanningBlock block, IReadOnlyList<DraftAssignment> others)
    {
        if(block.ProgramId is null)
        {
            return true;
        }
        PlanningProgram program = snapshot.Programs.Single(p => p.Id == block.ProgramId);
        HashSet<int> programBlocks = snapshot.Blocks.Where(b => b.ProgramId == program.Id).Select(b => b.Id).ToHashSet();
        double planned = others.Where(o => programBlocks.Contains(o.BlockId)).Sum(o => (o.End - o.Start).TotalMinutes);
        return planned + block.DurationMinutes <= program.RemainingMinutes;
    }
    private static bool HasInstrument(PlanningSnapshot snapshot, PlanningBlock block, DraftAssignment assignment)
    {
        PlanningTelescope telescope = snapshot.Telescopes.Single(t => t.Id == assignment.TelescopeId);
        PlanningInstrument? instrument = telescope.InstalledInstruments.SingleOrDefault(i => i.Id == assignment.InstrumentId);
        return instrument is not null && block.RequiredCapabilities.All(c => instrument.Capabilities.Contains(c));
    }

    public static bool HasWeather(PlanningSnapshot snapshot, DraftAssignment assignment)
    {
        PlanningBlock block = snapshot.Blocks.Single(b => b.Id == assignment.BlockId);
        for(DateTimeOffset minute = assignment.Start; minute < assignment.End; minute = minute.AddMinutes(1))
        {
            WeatherForecastHour? hour = snapshot.Weather.SingleOrDefault(w => w.Start <= minute && minute < w.Start.AddHours(1));
            if(!Allows(hour, block))
            {
                return false;
            }
        }
        return true;

        static bool Allows(WeatherForecastHour? hour, PlanningBlock block)
        {
            return hour is { Humidity: <= 85m, WindSpeed: <= 15m } && hour.CloudCover <= block.MaxCloudCover && hour.Seeing <= block.MaxSeeing;
        }
    }
    public static bool IsAllowed(PlanningSnapshot snapshot, DraftAssignment assignment, IReadOnlyList<DraftAssignment> others)
    {
        //Checks the rules of section 3 directly, minute by minute and pair by pair, without the code under test.
        PlanningBlock block = snapshot.Blocks.Single(b => b.Id == assignment.BlockId);
        if(block.Status != ObservationBlockStatus.Pending)
        {
            return false;
        }
        if(!IsInTime(snapshot, block, assignment))
        {
            return false;
        }
        if(!FitsQuota(snapshot, block, others))
        {
            return false;
        }
        if(!HasInstrument(snapshot, block, assignment))
        {
            return false;
        }
        if(!others.All(o => FitsBeside(snapshot, assignment, o, others)))
        {
            return false;
        }
        if(!FollowsPredecessors(block, assignment, others))
        {
            return false;
        }
        return IsVisible(snapshot, block, assignment) && HasWeather(snapshot, assignment);
    }
    public static bool IsValid(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> plan)
    {
        bool unique = plan.Select(a => a.BlockId).Distinct().Count() == plan.Count;
        return unique && plan.All(a => IsAllowed(snapshot, a, plan.Where(o => o != a).ToList()));
    }
    public static bool CanAdd(PlanningSnapshot snapshot, PlanningBlock block, IReadOnlyList<DraftAssignment> plan)
    {
        return snapshot.Telescopes.Any(t =>
        {
            return t.InstalledInstruments.Any(i =>
            {
                for(DateTimeOffset start = snapshot.Night.Start; start < snapshot.Night.End; start = start.AddMinutes(1))
                {
                    DraftAssignment assignment = new(block.Id, t.Id, i.Id, start, start.AddMinutes(block.DurationMinutes));
                    if(IsAllowed(snapshot, assignment, plan))
                    {
                        return true;
                    }
                }
                return false;
            });
        });
    }
}