using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

internal sealed record ObservationBlockQuery(
    [FromQuery(Name = "programId")] int? ProgramId,
    [FromQuery(Name = "status")] string? Status,
    [FromQuery(Name = "targetId")] int? TargetId,
    [FromQuery(Name = "timeCritical")] bool? TimeCritical,
    [FromQuery(Name = "satisfiableBy")] int? SatisfiableBy,
    [FromQuery(Name = "sort")] string? Sort,
    [FromQuery(Name = "page")] int Page = 1,
    [FromQuery(Name = "pageSize")] int PageSize = PageRequest.DefaultPageSize
);