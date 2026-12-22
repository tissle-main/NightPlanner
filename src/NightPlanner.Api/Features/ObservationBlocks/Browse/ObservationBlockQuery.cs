using NightPlanner.Api.Infrastructure.Paging;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

internal sealed record ObservationBlockQuery(
    int? ProgramId,
    string? Status,
    int? TargetId,
    bool? TimeCritical,
    int? SatisfiableBy,
    string? Sort,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize
);