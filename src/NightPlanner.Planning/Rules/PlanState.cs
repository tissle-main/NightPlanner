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
    #endregion

    #region Instance
    private readonly Dictionary<int, PlannedAssignment> byBlock = [];
    private readonly Dictionary<int, List<PlannedAssignment>> byTelescope = [];
    private readonly Dictionary<int, List<PlannedAssignment>> byInstrument = [];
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
        this.programMinutes[assignment.Block.ProgramId] = MinutesOf(assignment.Block.ProgramId) + assignment.Block.DurationMinutes;
    }
    public void Remove(int blockId)
    {
        PlannedAssignment assignment = this.byBlock[blockId];
        this.byBlock.Remove(blockId);
        this.byTelescope[assignment.Slot.TelescopeId].Remove(assignment);
        this.byInstrument[assignment.Slot.InstrumentId].Remove(assignment);
        this.programMinutes[assignment.Block.ProgramId] -= assignment.Block.DurationMinutes;
    }
    public PlannedAssignment? Find(int blockId)
    {
        return this.byBlock.GetValueOrDefault(blockId);
    }
    public IReadOnlyList<PlannedAssignment> OnTelescope(int telescopeId)
    {
        return this.byTelescope.GetValueOrDefault(telescopeId) ?? [];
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
        return MinutesOf(block.ProgramId) - own;
    }
    #endregion
}