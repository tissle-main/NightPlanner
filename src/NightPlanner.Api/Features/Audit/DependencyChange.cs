using System.Text.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.Audit;

internal sealed record DependencyChange(IReadOnlyList<DependencyResponse> Before, IReadOnlyList<DependencyResponse> After)
{
    #region Static
    public static IReadOnlyList<DependencyResponse> Copy(IReadOnlyList<Dependency> dependencies)
    {
        return dependencies.Select(d => new DependencyResponse(d.PredecessorId, d.LagMinutes)).OrderBy(d => d.PredecessorId).ToList();
    }
    public static DependencyChange? Parse(string? details)
    {
        return details is null ? null : JsonSerializer.Deserialize<DependencyChange>(details, JsonSerializerOptions.Web);
    }
    #endregion

    #region Instance
    public string ToDetails()
    {
        return JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
    }
    #endregion
}