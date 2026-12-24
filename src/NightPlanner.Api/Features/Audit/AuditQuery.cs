using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.Audit;

internal sealed record AuditQuery(
    [FromQuery(Name = "programId")] int? ProgramId,
    [FromQuery(Name = "userId")] string? UserId,
    [FromQuery(Name = "from")] DateTimeOffset? From,
    [FromQuery(Name = "to")] DateTimeOffset? To,
    [FromQuery(Name = "page")] int Page = 1,
    [FromQuery(Name = "pageSize")] int PageSize = PageRequest.DefaultPageSize
);