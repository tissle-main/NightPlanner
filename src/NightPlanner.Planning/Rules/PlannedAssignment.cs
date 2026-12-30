using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Place of a block in a plan that is being built.</summary>
/// <param name="Block">Assigned block.</param>
/// <param name="Slot">Telescope and instrument.</param>
/// <param name="Start">First minute of the observation, counted from the start of the night.</param>
/// <param name="End">Minute right after the observation, counted from the start of the night.</param>
internal sealed record PlannedAssignment(PlanningBlock Block, InstrumentSlot Slot, int Start, int End);