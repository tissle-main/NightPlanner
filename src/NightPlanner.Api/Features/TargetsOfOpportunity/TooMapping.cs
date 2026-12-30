using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Conversions for targets of opportunity.</summary>
internal static class TooMapping
{
    /// <summary>Converts an assignment to a place.</summary>
    /// <param name="assignment">Assignment to convert.</param>
    /// <returns>The converted response.</returns>
    private static TooPlaceResponse ToPlace(DraftAssignment assignment)
    {
        return new TooPlaceResponse(assignment.TelescopeId, assignment.InstrumentId, assignment.Start, assignment.End);
    }

    /// <summary>Converts a displaced assignment.</summary>
    /// <param name="displaced">Displaced assignment to convert.</param>
    /// <returns>The converted response.</returns>
    private static DisplacedBlockResponse ToResponse(DisplacedAssignment displaced)
    {
        return new DisplacedBlockResponse(
            ObId: displaced.Previous.BlockId,
            Value: decimal.Round(displaced.Value, 2),
            Cause: displaced.Overlaps ? DisplacedBlockResponse.OverlapCause : DisplacedBlockResponse.DependencyCause,
            Previous: ToPlace(displaced.Previous),
            Replacement: displaced.Replacement is null ? null : ToPlace(displaced.Replacement)
        );
    }

    /// <summary>Converts the found place to a response.</summary>
    /// <param name="placement">Found place of the target.</param>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="siteId">Identifier of the site.</param>
    /// <returns>The converted response.</returns>
    public static TooResponse ToResponse(this OpportunityPlacement placement, int blockId, Guid planId, int siteId)
    {
        return new TooResponse(
            ObId: blockId,
            PlanId: planId,
            SiteId: siteId,
            Night: placement.NightDate,
            TelescopeId: placement.Assignment.TelescopeId,
            InstrumentId: placement.Assignment.InstrumentId,
            Start: placement.Assignment.Start,
            End: placement.Assignment.End,
            DisplacedValue: decimal.Round(placement.DisplacedValue, 2),
            Displaced: placement.Displaced.Select(ToResponse).ToList()
        );
    }

    /// <summary>Converts a new block to the form used by the planning.</summary>
    /// <param name="block">New target of opportunity.</param>
    /// <returns>The converted object.</returns>
    public static PlanningBlock ToPlanning(this ObservationBlock block)
    {
        return new PlanningBlock(
            Id: block.Id,
            ProgramId: block.ProgramId,
            TargetId: block.TargetId,
            DurationMinutes: block.DurationMinutes,
            RequiredCapabilities: block.RequiredCapabilities,
            MaxCloudCover: block.MaxCloudCover,
            MaxSeeing: block.MaxSeeing,
            EarliestStart: block.EarliestStart,
            LatestStart: block.LatestStart,
            SubmittedOn: DateOnly.FromDateTime(block.SubmittedAt.UtcDateTime),
            Status: block.Status,
            Dependencies: []
        )
        {
            MaxMoonIllumination = block.MaxMoonIllumination,
            MinMoonDistanceDeg = block.MinMoonDistanceDeg,
        };
    }
}