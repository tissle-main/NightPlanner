using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.DataGen.Internal;

internal sealed record Workload(IReadOnlyList<ScienceProgram> Programs, IReadOnlyList<ObservationBlock> Blocks);