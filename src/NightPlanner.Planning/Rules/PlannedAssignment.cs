using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed record PlannedAssignment(PlanningBlock Block, InstrumentSlot Slot, int Start, int End);