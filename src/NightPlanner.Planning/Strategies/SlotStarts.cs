using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

/// <summary>Possible starts on one slot.</summary>
/// <param name="Slot">Telescope and instrument.</param>
/// <param name="Starts">Possible starts.</param>
internal sealed record SlotStarts(InstrumentSlot Slot, StartWindows Starts);