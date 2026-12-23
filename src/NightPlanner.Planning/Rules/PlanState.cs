using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class PlanState(NightConditions conditions)
{
    #region Static
    private static List<PlannedAssignment> ListFor(Dictionary<int, List<PlannedAssignment>> index, int key)
    {
        if(!index.TryGetValue(key, out List<PlannedAssignment>? list))
        {
            list = [];
            index.Add(key, list);
        }
        return list;
    }
    public static PlanState Of(NightConditions conditions, IReadOnlyList<DraftAssignment> assignments)
    {
        Dictionary<int, PlanningBlock> blocks = conditions.Snapshot.Blocks.ToDictionary(b => b.Id);
        PlanState plan = new(conditions);
        foreach(DraftAssignment assignment in assignments)
        {
            plan.Add(new PlannedAssignment(
                Block: blocks[assignment.BlockId],
                Slot: new InstrumentSlot(assignment.TelescopeId, assignment.InstrumentId),
                Start: conditions.MinuteOf(assignment.Start),
                End: conditions.MinuteOf(assignment.End)
            ));
        }
        return plan;
    }
    #endregion

    #region Instance
    private readonly Dictionary<int, PlannedAssignment> byBlock = [];
    private readonly Dictionary<int, List<PlannedAssignment>> byTelescope = [];
    private readonly Dictionary<int, List<PlannedAssignment>> byInstrument = [];
    private readonly Dictionary<int, List<PlannedAssignment>> targetsOfOpportunity = [];
    private readonly Dictionary<int, int> programMinutes = [];

    public NightConditions Conditions { get; } = conditions;
    public IReadOnlyList<PlannedAssignment> Assignments
    {
        get => this.byBlock.Values.OrderBy(a => a.Start).ThenBy(a => a.Slot.TelescopeId).ThenBy(a => a.Block.Id).ToList();
    }

    public void Add(PlannedAssignment assignment)
    {
        this.byBlock.Add(assignment.Block.Id, assignment);
        ListFor(this.byTelescope, assignment.Slot.TelescopeId).Add(assignment);
        ListFor(this.byInstrument, assignment.Slot.InstrumentId).Add(assignment);
        if(assignment.Block.ProgramId is int programId)
        {
            this.programMinutes[programId] = MinutesOf(programId) + assignment.Block.DurationMinutes;
        }
        else
        {
            ListFor(this.targetsOfOpportunity, assignment.Slot.TelescopeId).Add(assignment);
        }
    }
    public void Remove(int blockId)
    {
        PlannedAssignment assignment = this.byBlock[blockId];
        this.byBlock.Remove(blockId);
        this.byTelescope[assignment.Slot.TelescopeId].Remove(assignment);
        this.byInstrument[assignment.Slot.InstrumentId].Remove(assignment);
        if(assignment.Block.ProgramId is int programId)
        {
            this.programMinutes[programId] -= assignment.Block.DurationMinutes;
        }
        else
        {
            this.targetsOfOpportunity[assignment.Slot.TelescopeId].Remove(assignment);
        }
    }
    public PlannedAssignment? Find(int blockId)
    {
        return this.byBlock.GetValueOrDefault(blockId);
    }
    public IReadOnlyList<PlannedAssignment> OnTelescope(int telescopeId)
    {
        return this.byTelescope.GetValueOrDefault(telescopeId) ?? [];
    }
    public IReadOnlyList<PlannedAssignment> TargetsOfOpportunityOn(int telescopeId)
    {
        return this.targetsOfOpportunity.GetValueOrDefault(telescopeId) ?? [];
    }
    public IReadOnlyList<PlannedAssignment> WithInstrument(int instrumentId)
    {
        return this.byInstrument.GetValueOrDefault(instrumentId) ?? [];
    }
    public int MinutesOf(int programId)
    {
        return this.programMinutes.GetValueOrDefault(programId);
    }
    public int MinutesOfOthers(PlanningBlock block)
    {
        int own = Find(block.Id) is null ? 0 : block.DurationMinutes;
        return MinutesOf(block.ProgramId!.Value) - own;
    }
    #endregion
}