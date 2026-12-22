using System.Text.Json.Serialization;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Programs;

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