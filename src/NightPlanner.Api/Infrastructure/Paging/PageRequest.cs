using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Infrastructure.Paging;

internal static class PageRequest
{
    public const string InvalidCode = "paging_invalid";
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 500;

    public static bool IsValid(int page, int pageSize)
    {
        return page >= 1 && pageSize is >= 1 and <= MaxPageSize && page <= int.MaxValue / pageSize;
    }
    public static ProblemHttpResult Invalid()
    {
        return ProblemResults.Invalid(
            code: InvalidCode,
            detail: FormattableString.Invariant($"Page must be positive and page size must be between 1 and {MaxPageSize}.")
        );
    }
}