namespace NightPlanner.Planning.Configuration;

/// <summary>Number of instruments a telescope can carry.</summary>
/// <param name="TelescopeId">Telescope.</param>
/// <param name="Ports">Number of its ports.</param>
public sealed record TelescopePorts(int TelescopeId, int Ports);