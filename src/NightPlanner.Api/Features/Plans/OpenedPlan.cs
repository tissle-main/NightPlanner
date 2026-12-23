using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Plans;

internal sealed record OpenedPlan(
    NightPlan Plan,
    Site Site,
    Night Night,
    IReadOnlyDictionary<int, ObservationBlock> Blocks,
    IReadOnlyDictionary<int, ScienceProgram> Programs
)
{
    public ScienceProgram? ProgramOf(ObservationBlock block)
    {
        return block.ProgramId is int programId ? Programs[programId] : null;
    }
}