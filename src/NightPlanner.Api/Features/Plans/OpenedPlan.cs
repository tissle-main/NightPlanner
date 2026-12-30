using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Plan loaded for a change under locks, with everything the change needs.</summary>
/// <param name="Plan">Plan to change.</param>
/// <param name="Site">Site of the plan.</param>
/// <param name="Night">Night of the plan.</param>
/// <param name="Blocks">Blocks of the plan and the additionally requested ones, by identifier.</param>
/// <param name="Programs">Programs of these blocks, by identifier.</param>
internal sealed record OpenedPlan(
    NightPlan Plan,
    Site Site,
    Night Night,
    IReadOnlyDictionary<int, ObservationBlock> Blocks,
    IReadOnlyDictionary<int, ScienceProgram> Programs
)
{
    /// <summary>Returns the program of the block, or null for a target of opportunity.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The program of the block, or null for a target of opportunity.</returns>
    public ScienceProgram? ProgramOf(ObservationBlock block)
    {
        return block.ProgramId is int programId ? Programs[programId] : null;
    }
}