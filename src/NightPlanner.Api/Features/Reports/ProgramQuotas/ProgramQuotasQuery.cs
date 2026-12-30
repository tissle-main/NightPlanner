using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

/// <summary>Filter, order and paging of the quota report.</summary>
/// <param name="Category">Only programs of this category.</param>
/// <param name="Sort">Field to sort by, with a minus for the descending order.</param>
/// <param name="Page">Page number, starting from one.</param>
/// <param name="PageSize">Number of programs on a page.</param>
internal sealed record ProgramQuotasQuery(
    [FromQuery(Name = "category")] string? Category,
    [FromQuery(Name = "sort")] string? Sort,
    [FromQuery(Name = "page")] int Page = 1,
    [FromQuery(Name = "pageSize")] int PageSize = PageRequest.DefaultPageSize
);