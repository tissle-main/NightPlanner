using System.Text.Json.Serialization;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Programs;

/// <summary>Science program in a response.</summary>
/// <param name="Id">Identifier of the program.</param>
/// <param name="Name">Name of the program.</param>
/// <param name="Category">Scientific priority.</param>
/// <param name="PrincipalInvestigatorId">User who leads the program.</param>
/// <param name="AllocatedMinutes">Total quota, in minutes.</param>
/// <param name="UsedMinutes">Minutes of completed observations.</param>
/// <param name="ReservedMinutes">Minutes of blocks that are scheduled or being observed.</param>
/// <param name="RemainingMinutes">Minutes that can still be reserved.</param>
internal sealed record ProgramResponse(
    int Id,
    string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ProgramCategory>))] ProgramCategory Category,
    string PrincipalInvestigatorId,
    int AllocatedMinutes,
    int UsedMinutes,
    int ReservedMinutes,
    int RemainingMinutes
);