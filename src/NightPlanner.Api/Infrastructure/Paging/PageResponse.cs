namespace NightPlanner.Api.Infrastructure.Paging;

internal sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);