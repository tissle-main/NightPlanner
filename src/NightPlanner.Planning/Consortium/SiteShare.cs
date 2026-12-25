using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Consortium;

internal sealed record SiteShare(IReadOnlyList<PlanningBlock> Blocks, IReadOnlyList<PlanningProgram> Programs);