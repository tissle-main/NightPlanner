using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

internal sealed record ProgramQuotasQuery(
    [FromQuery(Name = "category")] string? Category,
    [FromQuery(Name = "sort")] string? Sort,
    [FromQuery(Name = "page")] int Page = 1,
    [FromQuery(Name = "pageSize")] int PageSize = PageRequest.DefaultPageSize
);