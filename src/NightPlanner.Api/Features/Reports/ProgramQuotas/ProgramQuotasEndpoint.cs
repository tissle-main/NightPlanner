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

internal static class ProgramQuotasEndpoint
{
    private const int PressureDecimals = 4;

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

    public static IEndpointRouteBuilder MapProgramQuotas(this IEndpointRouteBuilder app)
    {
        app.MapGet("/program-quotas", GetAsync);
        return app;
    }
}