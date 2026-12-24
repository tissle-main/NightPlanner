using System.Linq.Expressions;
using NightPlanner.Api.Features.ObservationBlocks.Browse;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

internal static class ProgramQuotasSort
{
    public const string Fields = "programId, name, category, allocatedMinutes, usedMinutes, reservedMinutes, remainingMinutes, "
        + "pendingDemandMinutes, pressure";

    public static IQueryable<ProgramQuotaResponse>? Apply(IQueryable<ProgramQuotaResponse> quotas, string? sort)
    {
        //The ID is always the last key, so that pages stay stable when the main key repeats.
        string requested = sort ?? "name";
        bool descending = requested.StartsWith(ObservationBlockSort.DescendingPrefix);
        string field = descending ? requested[1..] : requested;
        return field switch
        {
            "programId" => By(q => q.ProgramId),
            "name" => By(q => q.Name),
            "category" => By(q => q.Category),
            "allocatedMinutes" => By(q => q.AllocatedMinutes),
            "usedMinutes" => By(q => q.UsedMinutes),
            "reservedMinutes" => By(q => q.ReservedMinutes),
            "remainingMinutes" => By(q => q.RemainingMinutes),
            "pendingDemandMinutes" => By(q => q.PendingDemandMinutes),
            "pressure" => ByPressure(),
            _ => null,
        };

        IQueryable<ProgramQuotaResponse> By<TKey>(Expression<Func<ProgramQuotaResponse, TKey>> key)
        {
            IOrderedQueryable<ProgramQuotaResponse> ordered = descending ? quotas.OrderByDescending(key) : quotas.OrderBy(key);
            return ordered.ThenBy(q => q.ProgramId);
        }

        IQueryable<ProgramQuotaResponse> ByPressure()
        {
            //PostgreSQL puts nulls first in descending order; programs without a pressure stay last in both.
            IOrderedQueryable<ProgramQuotaResponse> known = quotas.OrderBy(q => q.RemainingMinutes == 0);
            IOrderedQueryable<ProgramQuotaResponse> ordered = descending ? known.ThenByDescending(q => q.Pressure) : known.ThenBy(q => q.Pressure);
            return ordered.ThenBy(q => q.ProgramId);
        }
    }
}