namespace NightPlanner.Planning.Rules;

/// <summary>Telescope with one of the instruments installed on it.</summary>
/// <param name="TelescopeId">Telescope.</param>
/// <param name="InstrumentId">Installed instrument.</param>
internal readonly record struct InstrumentSlot(int TelescopeId, int InstrumentId);