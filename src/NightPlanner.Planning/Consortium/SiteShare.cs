using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Consortium;

/// <summary>Part of the common work given to one site.</summary>
/// <param name="Blocks">Blocks that the site may plan.</param>
/// <param name="Programs">Programs with the minutes that the site may spend.</param>
internal sealed record SiteShare(IReadOnlyList<PlanningBlock> Blocks, IReadOnlyList<PlanningProgram> Programs);