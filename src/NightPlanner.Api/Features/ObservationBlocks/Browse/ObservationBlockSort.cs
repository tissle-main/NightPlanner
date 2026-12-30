using System.Linq.Expressions;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

/// <summary>Sorting of observation blocks.</summary>
internal static class ObservationBlockSort
{
    /// <summary>Prefix of a field name that asks for the descending order.</summary>
    public const char DescendingPrefix = '-';

    /// <summary>Supported fields, for error messages.</summary>
    public const string Fields = "id, durationMinutes, earliestStart, status, submittedAt";

    /// <summary>Sorts the blocks, or returns null when the field is not supported.</summary>
    /// <param name="blocks">Blocks to sort.</param>
    /// <param name="sort">Field to sort by, with a minus for the descending order; null for the default order.</param>
    /// <returns>The sorted blocks, or null when the field is not supported.</returns>
    public static IQueryable<ObservationBlock>? Apply(IQueryable<ObservationBlock> blocks, string? sort)
    {
        //The ID is always the last key, so that pages stay stable when the main key repeats.
        string requested = sort ?? "id";
        bool descending = requested.StartsWith(DescendingPrefix);
        string field = descending ? requested[1..] : requested;
        return field switch
        {
            "id" => By(o => o.Id),
            "durationMinutes" => By(o => o.DurationMinutes),
            "earliestStart" => By(o => o.EarliestStart),
            "status" => By(o => o.Status),
            "submittedAt" => By(o => o.SubmittedAt),
            _ => null,
        };

        IQueryable<ObservationBlock> By<TKey>(Expression<Func<ObservationBlock, TKey>> key)
        {
            IOrderedQueryable<ObservationBlock> ordered = descending ? blocks.OrderByDescending(key) : blocks.OrderBy(key);
            return ordered.ThenBy(o => o.Id);
        }
    }
}