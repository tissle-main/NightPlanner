using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

internal sealed record SlotStarts(InstrumentSlot Slot, StartWindows Starts);