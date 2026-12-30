namespace NightPlanner.Api.Infrastructure.Paging;

/// <summary>Page of a list.</summary>
/// <typeparam name="T">Type of the items.</typeparam>
/// <param name="Items">Items of the page.</param>
/// <param name="Page">Page number, starting from one.</param>
/// <param name="PageSize">Number of items on a page.</param>
/// <param name="Total">Number of all the items.</param>
internal sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);