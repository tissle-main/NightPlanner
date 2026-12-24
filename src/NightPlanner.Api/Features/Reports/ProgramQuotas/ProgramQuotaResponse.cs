using System.Text.Json.Serialization;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

internal sealed record ProgramQuotaResponse
{
    public required int ProgramId { get; init; }
    public required string Name { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<ProgramCategory>))]
    public required ProgramCategory Category { get; init; }
    public required int AllocatedMinutes { get; init; }
    public required int UsedMinutes { get; init; }
    public required int ReservedMinutes { get; init; }
    public required int RemainingMinutes { get; init; }
    public required int PendingDemandMinutes { get; init; }
    public required decimal? Pressure { get; init; }
}