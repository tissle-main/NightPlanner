using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Audit;

/// <summary>Endpoint for reading the audit log.</summary>
internal static class AuditFeature
{
    /// <summary>Applies the filters that are set in the query.</summary>
    /// <param name="entries">Entries to filter.</param>
    /// <param name="query">Parameters of the request.</param>
    /// <returns>Query of the entries that pass all the filters.</returns>
    private static IQueryable<AuditEntry> Filter(IQueryable<AuditEntry> entries, AuditQuery query)
    {
        if(query.ProgramId is int programId)
        {
            entries = entries.Where(e => e.ProgramId == programId);
        }
        if(query.UserId is string userId)
        {
            entries = entries.Where(e => e.UserId == userId);
        }
        if(query.From?.ToUniversalTime() is DateTimeOffset from)
        {
            entries = entries.Where(e => e.OccurredAt >= from);
        }
        if(query.To?.ToUniversalTime() is DateTimeOffset to)
        {
            entries = entries.Where(e => e.OccurredAt < to);
        }
        return entries;
    }

    /// <summary>Converts an entry to a response.</summary>
    /// <param name="entry">Entry to convert.</param>
    /// <returns>The converted response.</returns>
    private static AuditEntryResponse ToResponse(AuditEntry entry)
    {
        return new AuditEntryResponse(
            Id: entry.Id,
            OccurredAt: entry.OccurredAt,
            UserId: entry.UserId,
            Action: entry.Action.ToString(),
            ProgramId: entry.ProgramId,
            ObId: entry.ObservationBlockId,
            CauseObId: entry.CauseBlockId,
            Dependencies: DependencyChange.Parse(entry.Details)
        );
    }

    /// <summary>Returns a page of the entries that match the query.</summary>
    /// <param name="query">Parameters of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
    private static async Task<Results<Ok<PageResponse<AuditEntryResponse>>, ProblemHttpResult>> ListAsync(
        [AsParameters] AuditQuery query,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        if(!PageRequest.IsValid(query.Page, query.PageSize))
        {
            return PageRequest.Invalid();
        }
        if(query.From >= query.To)
        {
            return ProblemResults.Invalid(AuditCodes.PeriodInvalid, "The period must end after it starts.");
        }
        IQueryable<AuditEntry> entries = Filter(db.AuditEntries.AsNoTracking(), query);
        int total = await entries.CountAsync(cancellationToken);
        IQueryable<AuditEntry> newest = entries.OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id);
        List<AuditEntry> page = await newest.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<AuditEntryResponse>(page.Select(ToResponse).ToList(), query.Page, query.PageSize, total));
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/audit", ListAsync);
        endpoint.WithTags("Audit");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}