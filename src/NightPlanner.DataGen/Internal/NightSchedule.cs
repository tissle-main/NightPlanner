namespace NightPlanner.DataGen.Internal;

/// <summary>All the generated nights.</summary>
/// <param name="Nights">Nights of all the sites.</param>
internal sealed record NightSchedule(IReadOnlyList<NightContext> Nights);