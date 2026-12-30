using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Selection of the response fields of observation blocks.</summary>
internal static class ObservationBlockProjection
{
    /// <summary>Selects the fields of the response in the database query.</summary>
    /// <param name="blocks">Blocks to select from.</param>
    /// <returns>Query of the responses.</returns>
    public static IQueryable<ObservationBlockResponse> ToResponses(this IQueryable<ObservationBlock> blocks)
    {
        return blocks.Select(
            o => new ObservationBlockResponse(
                Id: o.Id,
                ProgramId: o.ProgramId,
                TargetId: o.TargetId,
                DurationMinutes: o.DurationMinutes,
                RequiredCapabilities: o.RequiredCapabilities,
                MaxCloudCover: o.MaxCloudCover,
                MaxSeeing: o.MaxSeeing,
                MaxMoonIllumination: o.MaxMoonIllumination,
                MinMoonDistanceDeg: o.MinMoonDistanceDeg,
                EarliestStart: o.EarliestStart,
                LatestStart: o.LatestStart,
                SeriesId: o.SeriesId,
                FirstNight: o.FirstNight,
                LastNight: o.LastNight,
                TimeCritical: o.EarliestStart != null || o.SeriesId != null,
                IsToo: o.ProgramId == null,
                Status: o.Status,
                LastReturnReason: o.LastReturnReason,
                FailedAttempts: o.FailedAttempts,
                SubmittedAt: o.SubmittedAt,
                StartedAt: o.StartedAt,
                CompletedAt: o.CompletedAt,
                Dependencies: o.Dependencies.OrderBy(d => d.PredecessorId).Select(d => new DependencyResponse(d.PredecessorId, d.LagMinutes)).ToList()
            )
        );
    }
}