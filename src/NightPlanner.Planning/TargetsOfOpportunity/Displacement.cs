using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Possible place of a target of opportunity with its cost.</summary>
/// <param name="Slot">Telescope and instrument.</param>
/// <param name="Start">First minute of the observation, counted from the start of the night.</param>
/// <param name="Cost">Value of what has to be displaced, in score-minutes.</param>
internal sealed record Displacement(InstrumentSlot Slot, int Start, long Cost);