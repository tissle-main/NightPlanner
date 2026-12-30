using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Version of a plan in a response.</summary>
/// <param name="Number">Number of the version.</param>
/// <param name="Author">User who made the change; null when the system made it.</param>
/// <param name="Cause">What led to the change.</param>
/// <param name="RestoredVersion">Version restored by a rollback; null for other changes.</param>
/// <param name="CreatedAt">Moment of the change.</param>
/// <param name="Changes">Difference from the previous version.</param>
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
    /// <summary>Converts a version to a response.</summary>
    /// <param name="version">Version to convert.</param>
    /// <param name="previous">Version before this one; null for the first one.</param>
    /// <returns>The converted response.</returns>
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