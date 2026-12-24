using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

internal sealed record PlanVersionResponse(
    int Number,
    string? Author,
    string Cause,
    int? RestoredVersion,
    DateTimeOffset CreatedAt,
    PlanDiffResponse Changes
)
{
    #region Static
    public static PlanVersionResponse From(PlanVersion version, PlanVersion? previous)
    {
        return new PlanVersionResponse(
            Number: version.Number,
            Author: version.AuthorId,
            Cause: version.Cause.ToString(),
            RestoredVersion: version.RestoredNumber,
            CreatedAt: version.CreatedAt,
            Changes: PlanDiffResponse.Between(previous, version)
        );
    }
    #endregion
}