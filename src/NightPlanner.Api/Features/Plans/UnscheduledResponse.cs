namespace NightPlanner.Api.Features.Plans;

/// <summary>Page of the blocks that did not get into a plan, with totals.</summary>
/// <param name="CountsByReason">Number of blocks for each reason.</param>
/// <param name="Items">Blocks of the page.</param>
/// <param name="Page">Page number, starting from one.</param>
/// <param name="PageSize">Number of blocks on a page.</param>
/// <param name="Total">Number of all the blocks.</param>
internal sealed record UnscheduledResponse(
    IReadOnlyDictionary<string, int> CountsByReason,
    IReadOnlyList<UnscheduledBlockResponse> Items,
    int Page,
    int PageSize,
    int Total
);