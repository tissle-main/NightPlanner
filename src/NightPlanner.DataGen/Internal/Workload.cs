using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generated programs and their blocks.</summary>
/// <param name="Programs">Programs.</param>
/// <param name="Blocks">Blocks; the first ones belong to the slots, in the same order.</param>
internal sealed record Workload(IReadOnlyList<ScienceProgram> Programs, IReadOnlyList<ObservationBlock> Blocks);