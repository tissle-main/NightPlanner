namespace NightPlanner.Api.Features.Plans;

internal sealed record UnscheduledResponse(
    IReadOnlyDictionary<string, int> CountsByReason,
    IReadOnlyList<UnscheduledBlockResponse> Items,
    int Page,
    int PageSize,
    int Total
);