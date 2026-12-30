using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Assignments of a plan that is being built, indexed for the rules.</summary>
/// <param name="conditions">Conditions of the planned night.</param>
internal sealed class PlanState(NightConditions conditions)
{
    #region Static
    /// <summary>Returns the list stored under the key and creates it when there is none.</summary>
    /// <param name="index">Lists of assignments by key.</param>
    /// <param name="key">Key of the list.</param>
    /// <returns>The list stored under the key.</returns>
    private static List<PlannedAssignment> ListFor(Dictionary<int, List<PlannedAssignment>> index, int key)
    {
        if(!index.TryGetValue(key, out List<PlannedAssignment>? list))
        {
            list = [];
            index.Add(key, list);
        }
        return list;
    }

    /// <summary>Creates a state with the given assignments without checking them.</summary>
    /// <param name="conditions">Conditions of the night.</param>
    /// <param name="assignments">Assignments to put into the plan.</param>
    /// <returns>The new state of the plan.</returns>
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
    /// <summary>Assignments by block.</summary>
    private readonly Dictionary<int, PlannedAssignment> byBlock = [];

    /// <summary>Assignments by telescope.</summary>
    private readonly Dictionary<int, List<PlannedAssignment>> byTelescope = [];

    /// <summary>Assignments by instrument.</summary>
    private readonly Dictionary<int, List<PlannedAssignment>> byInstrument = [];

    /// <summary>Assignments of targets of opportunity by telescope.</summary>
    private readonly Dictionary<int, List<PlannedAssignment>> targetsOfOpportunity = [];

    /// <summary>Planned minutes by program.</summary>
    private readonly Dictionary<int, int> programMinutes = [];

    /// <summary>Conditions of the planned night.</summary>
    public NightConditions Conditions { get; } = conditions;

    /// <summary>All the assignments, ordered by start, telescope and block.</summary>
    public IReadOnlyList<PlannedAssignment> Assignments
    {
        get => this.byBlock.Values.OrderBy(a => a.Start).ThenBy(a => a.Slot.TelescopeId).ThenBy(a => a.Block.Id).ToList();
    }

    /// <summary>Adds an assignment without checking the rules.</summary>
    /// <param name="assignment">Assignment to add.</param>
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

    /// <summary>Removes the assignment of the block.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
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

    /// <summary>Returns the assignment of the block, or null when it is not planned.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <returns>The assignment of the block, or null when it is not planned.</returns>
    public PlannedAssignment? Find(int blockId)
    {
        return this.byBlock.GetValueOrDefault(blockId);
    }

    /// <summary>Returns the assignments of the telescope in no particular order.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>The assignments of the telescope in no particular order.</returns>
    public IReadOnlyList<PlannedAssignment> OnTelescope(int telescopeId)
    {
        return this.byTelescope.GetValueOrDefault(telescopeId) ?? [];
    }

    /// <summary>Returns the targets of opportunity assigned to the telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>The targets of opportunity assigned to the telescope.</returns>
    public IReadOnlyList<PlannedAssignment> TargetsOfOpportunityOn(int telescopeId)
    {
        return this.targetsOfOpportunity.GetValueOrDefault(telescopeId) ?? [];
    }

    /// <summary>Returns the assignments of the instrument in no particular order.</summary>
    /// <param name="instrumentId">Identifier of the instrument.</param>
    /// <returns>The assignments of the instrument in no particular order.</returns>
    public IReadOnlyList<PlannedAssignment> WithInstrument(int instrumentId)
    {
        return this.byInstrument.GetValueOrDefault(instrumentId) ?? [];
    }

    /// <summary>Returns the planned minutes of the program.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <returns>The planned minutes of the program.</returns>
    public int MinutesOf(int programId)
    {
        return this.programMinutes.GetValueOrDefault(programId);
    }

    /// <summary>Returns the planned minutes of the program of the block without the block itself.</summary>
    /// <param name="block">Block that is left out, with its program.</param>
    /// <returns>The planned minutes of the program of the block without the block itself.</returns>
    public int MinutesOfOthers(PlanningBlock block)
    {
        int own = Find(block.Id) is null ? 0 : block.DurationMinutes;
        return MinutesOf(block.ProgramId!.Value) - own;
    }
    #endregion
}