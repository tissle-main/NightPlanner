using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Infrastructure.Paging;

/// <summary>Rules for the paging parameters.</summary>
internal static class PageRequest
{
    /// <summary>The page number or size is out of range.</summary>
    public const string InvalidCode = "paging_invalid";

    /// <summary>Page size when none is given.</summary>
    public const int DefaultPageSize = 100;

    /// <summary>Largest page size.</summary>
    public const int MaxPageSize = 500;

    /// <summary>Tells whether the parameters are within the limits.</summary>
    /// <param name="page">Page number, starting from one.</param>
    /// <param name="pageSize">Number of items on a page.</param>
    /// <returns><c>true</c> if the parameters are within the limits; otherwise, <c>false</c>.</returns>
    public static bool IsValid(int page, int pageSize)
    {
        return page >= 1 && pageSize is >= 1 and <= MaxPageSize && page <= int.MaxValue / pageSize;
    }

    /// <summary>Returns the error for wrong parameters.</summary>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult Invalid()
    {
        return ProblemResults.Invalid(
            code: InvalidCode,
            detail: FormattableString.Invariant($"Page must be positive and page size must be between 1 and {MaxPageSize}.")
        );
    }
}