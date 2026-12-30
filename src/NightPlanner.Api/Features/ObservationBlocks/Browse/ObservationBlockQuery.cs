using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

/// <summary>Filters, order and paging of observation blocks.</summary>
/// <param name="ProgramId">Only blocks of this program.</param>
/// <param name="Status">Only blocks in this status.</param>
/// <param name="TargetId">Only blocks of this target.</param>
/// <param name="TimeCritical">Only blocks that are, or are not, time-critical.</param>
/// <param name="SatisfiableBy">Only blocks whose requirements this instrument meets.</param>
/// <param name="Sort">Field to sort by, with a minus for the descending order.</param>
/// <param name="Page">Page number, starting from one.</param>
/// <param name="PageSize">Number of blocks on a page.</param>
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