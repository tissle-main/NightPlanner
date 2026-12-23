using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Availability;

public static class AvailabilitySearch
{
    private const int ProbeId = 0;
    private const int NoTarget = 0;

    private static PlanningBlock BlockWithoutProgram(int id, int durationMinutes)
    {
        //Without a program the change-over, dependencies and quota do not apply, exactly as the search for free time requires.
        return new PlanningBlock(
            Id: id,
            ProgramId: null,
            TargetId: NoTarget,
            DurationMinutes: durationMinutes,
            RequiredCapabilities: [],
            MaxCloudCover: Limits.PercentMax,
            MaxSeeing: decimal.MaxValue,
            EarliestStart: null,
            LatestStart: null,
            SubmittedOn: DateOnly.MinValue,
            Status: ObservationBlockStatus.Pending,
            Dependencies: []
        );
    }
    private static PlanningBlock CreateProbe(AvailabilityRequest request, TimeInterval night)
    {
        PlanningBlock probe = BlockWithoutProgram(ProbeId, request.MinDurationMinutes);
        DateTimeOffset end = request.To < night.End ? request.To : night.End;
        return probe with
        {
            TargetId = request.TargetId ?? NoTarget,
            RequiredCapabilities = request.RequiredCapabilities,
            MaxCloudCover = request.MaxCloudCover ?? probe.MaxCloudCover,
            MaxSeeing = request.MaxSeeing ?? probe.MaxSeeing,
            EarliestStart = request.From,
            LatestStart = end.AddMinutes(-request.MinDurationMinutes),
        };
    }
    private static PlanState Occupy(PublishedNight night)
    {
        //Only the time of the assignments matters here, so their blocks are not loaded.
        IEnumerable<PlanningBlock> blocks = night.Assignments.Select(a => BlockWithoutProgram(a.BlockId, (int)(a.End - a.Start).TotalMinutes));
        PlanningSnapshot snapshot = night.Snapshot with
        {
            Blocks = blocks.ToList(),
        };
        return PlanState.Of(new NightConditions(snapshot), night.Assignments);
    }
    public static IReadOnlyList<FreeInterval> Find(PublishedNight night, AvailabilityRequest request)
    {
        RuleSet rules = request.TargetId is null ? RuleSet.ForAnyTarget : RuleSet.Standard;
        PlanningBlock probe = CreateProbe(request, night.Snapshot.Night);
        PlanState plan = Occupy(night);
        List<FreeInterval> found = [];
        foreach(InstrumentSlot slot in plan.Conditions.Slots)
        {
            StartWindows possible = rules.RestrictByConditions(probe, slot, plan);
            foreach(StartRange starts in rules.RestrictByPlan(probe, slot, plan, possible).Ranges)
            {
                //The probe fits at every start of the range, so the free time lasts until the end of the latest one.
                DateTimeOffset start = plan.Conditions.TimeOf(starts.First);
                DateTimeOffset end = plan.Conditions.TimeOf(starts.Last + probe.DurationMinutes);
                found.Add(new FreeInterval(slot.TelescopeId, slot.InstrumentId, start, end));
            }
        }
        return found.OrderBy(f => f.Start).ThenBy(f => f.TelescopeId).ThenBy(f => f.InstrumentId).ToList();
    }
}