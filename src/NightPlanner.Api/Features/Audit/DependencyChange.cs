using System.Text.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.Audit;

/// <summary>Dependencies of a block before and after a change, as stored in the audit log.</summary>
/// <param name="Before">Previous dependencies.</param>
/// <param name="After">New dependencies.</param>
internal sealed record DependencyChange(IReadOnlyList<DependencyResponse> Before, IReadOnlyList<DependencyResponse> After)
{
    #region Static
    /// <summary>Returns a copy of the dependencies, ordered by predecessor.</summary>
    /// <param name="dependencies">Dependencies to copy.</param>
    /// <returns>A copy of the dependencies, ordered by predecessor.</returns>
    public static IReadOnlyList<DependencyResponse> Copy(IReadOnlyList<Dependency> dependencies)
    {
        return dependencies.Select(d => new DependencyResponse(d.PredecessorId, d.LagMinutes)).OrderBy(d => d.PredecessorId).ToList();
    }

    /// <summary>Reads the change from the details of an entry; returns null when there are none.</summary>
    /// <param name="details">Details of the entry in JSON; null when there are none.</param>
    /// <returns>The change, or null when the entry has none.</returns>
    public static DependencyChange? Parse(string? details)
    {
        return details is null ? null : JsonSerializer.Deserialize<DependencyChange>(details, JsonSerializerOptions.Web);
    }
    #endregion

    #region Instance
    /// <summary>Converts the change to the details of an entry.</summary>
    /// <returns>Details in JSON.</returns>
    public string ToDetails()
    {
        return JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
    }
    #endregion
}