using System.Linq.Expressions;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

internal static class ObservationBlockSort
{
    public const char DescendingPrefix = '-';
    public const string Fields = "id, durationMinutes, earliestStart, status, submittedAt";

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