using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.TargetsOfOpportunity;

internal sealed record Displacement(InstrumentSlot Slot, int Start, long Cost);