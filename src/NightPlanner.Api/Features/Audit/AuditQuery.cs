using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.Audit;

/// <summary>Filters and paging of the audit log.</summary>
/// <param name="ProgramId">Only entries of this program.</param>
/// <param name="UserId">Only entries of this user.</param>
/// <param name="From">Only entries at or after this moment.</param>
/// <param name="To">Only entries before this moment.</param>
/// <param name="Page">Page number, starting from one.</param>
/// <param name="PageSize">Number of entries on a page.</param>
internal sealed record AuditQuery(
    [FromQuery(Name = "programId")] int? ProgramId,
    [FromQuery(Name = "userId")] string? UserId,
    [FromQuery(Name = "from")] DateTimeOffset? From,
    [FromQuery(Name = "to")] DateTimeOffset? To,
    [FromQuery(Name = "page")] int Page = 1,
    [FromQuery(Name = "pageSize")] int PageSize = PageRequest.DefaultPageSize
);