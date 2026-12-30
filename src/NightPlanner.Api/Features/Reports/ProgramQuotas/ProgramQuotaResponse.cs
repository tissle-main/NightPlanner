using System.Text.Json.Serialization;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

/// <summary>Use of the quota of a program.</summary>
internal sealed record ProgramQuotaResponse
{
    /// <summary>Identifier of the program.</summary>
    public required int ProgramId { get; init; }

    /// <summary>Name of the program.</summary>
    public required string Name { get; init; }

    /// <summary>Scientific priority.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ProgramCategory>))]
    public required ProgramCategory Category { get; init; }

    /// <summary>Total quota, in minutes.</summary>
    public required int AllocatedMinutes { get; init; }

    /// <summary>Minutes of completed observations.</summary>
    public required int UsedMinutes { get; init; }

    /// <summary>Minutes of blocks that are scheduled or being observed.</summary>
    public required int ReservedMinutes { get; init; }

    /// <summary>Minutes that can still be reserved.</summary>
    public required int RemainingMinutes { get; init; }

    /// <summary>Minutes of the blocks that wait to be planned.</summary>
    public required int PendingDemandMinutes { get; init; }

    /// <summary>Waiting minutes divided by the remaining ones; null when nothing remains.</summary>
    public required decimal? Pressure { get; init; }
}