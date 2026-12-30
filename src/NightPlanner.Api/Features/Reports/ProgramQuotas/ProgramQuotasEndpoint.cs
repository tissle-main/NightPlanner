using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.ObservationBlocks.Browse;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Reports.ProgramQuotas;

/// <summary>Endpoint of the report on program quotas.</summary>
internal static class ProgramQuotasEndpoint
{
    /// <summary>Decimal places of the pressure.</summary>
    private const int PressureDecimals = 4;

    /// <summary>Joins the programs with the demand of their waiting blocks.</summary>
    /// <param name="programs">Programs to select from.</param>
    /// <param name="blocks">Blocks from which the demand is counted.</param>
    /// <returns>Query of the responses.</returns>
    private static IQueryable<ProgramQuotaResponse> Project(IQueryable<ScienceProgram> programs, IQueryable<ObservationBlock> blocks)
    {
        var demands = blocks.Where(o => o.Status == ObservationBlockStatus.Pending && o.ProgramId != null).GroupBy(o => o.ProgramId).Select(
            g => new { ProgramId = g.Key, Minutes = g.Sum(o => o.DurationMinutes) }
        );
        var matches = programs.GroupJoin(
            inner: demands,
            outerKeySelector: p => p.Id,
            innerKeySelector: d => d.ProgramId,
            resultSelector: static (program, matched) => new { Program = program, Matched = matched }
        );
        var rows = matches.SelectMany(
            collectionSelector: x => x.Matched.Select(d => (int?)d.Minutes).DefaultIfEmpty(),
            resultSelector: static (x, minutes) => new
            {
                x.Program,
                Remaining = x.Program.AllocatedMinutes - x.Program.UsedMinutes - x.Program.ReservedMinutes,
                Pending = minutes ?? 0,
            }
        );
        return rows.Select(
            x => new ProgramQuotaResponse
            {
                ProgramId = x.Program.Id,
                Name = x.Program.Name,
                Category = x.Program.Category,
                AllocatedMinutes = x.Program.AllocatedMinutes,
                UsedMinutes = x.Program.UsedMinutes,
                ReservedMinutes = x.Program.ReservedMinutes,
                RemainingMinutes = x.Remaining,
                PendingDemandMinutes = x.Pending,
                Pressure = x.Remaining == 0 ? null : Math.Round((decimal)x.Pending / x.Remaining, PressureDecimals),
            }
        );
    }

    /// <summary>Returns a page of the report.</summary>
    /// <param name="query">Parameters of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
    private static async Task<Results<Ok<PageResponse<ProgramQuotaResponse>>, ProblemHttpResult>> GetAsync(
        [AsParameters] ProgramQuotasQuery query,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        if(!PageRequest.IsValid(query.Page, query.PageSize))
        {
            return PageRequest.Invalid();
        }
        IQueryable<ScienceProgram> programs = db.Programs.AsNoTracking();
        if(query.Category is not null)
        {
            if(EnumNames.Parse<ProgramCategory>(query.Category) is not ProgramCategory category)
            {
                return ProblemResults.Invalid(ReportCodes.CategoryFilterInvalid, $"Unknown category '{query.Category}'.");
            }
            programs = programs.Where(p => p.Category == category);
        }
        if(ProgramQuotasSort.Apply(Project(programs, db.ObservationBlocks), query.Sort) is not IQueryable<ProgramQuotaResponse> sorted)
        {
            return ProblemResults.Invalid(
                code: ObservationBlockCodes.SortInvalid,
                detail: $"Sort must be one of {ProgramQuotasSort.Fields}, optionally prefixed with '{ObservationBlockSort.DescendingPrefix}'."
            );
        }
        int total = await programs.CountAsync(cancellationToken);
        IQueryable<ProgramQuotaResponse> paged = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        List<ProgramQuotaResponse> items = await paged.ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<ProgramQuotaResponse>(items, query.Page, query.PageSize, total));
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapProgramQuotas(this IEndpointRouteBuilder app)
    {
        app.MapGet("/program-quotas", GetAsync);
        return app;
    }
}