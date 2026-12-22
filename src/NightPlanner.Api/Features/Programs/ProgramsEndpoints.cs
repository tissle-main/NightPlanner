using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Programs;

internal static class ProgramsEndpoints
{
    public const string ProgramNotFoundCode = "program_not_found";
    public const string PagingInvalidCode = "paging_invalid";
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 500;

    private static IQueryable<ProgramResponse> Project(IQueryable<ScienceProgram> programs)
    {
        return programs.Select(
            p => new ProgramResponse(
                Id: p.Id,
                Name: p.Name,
                Category: p.Category,
                PrincipalInvestigatorId: p.PrincipalInvestigatorId,
                AllocatedMinutes: p.AllocatedMinutes,
                UsedMinutes: p.UsedMinutes,
                ReservedMinutes: p.ReservedMinutes,
                RemainingMinutes: p.AllocatedMinutes - p.UsedMinutes - p.ReservedMinutes
            )
        );
    }
    private static async Task<Results<Ok<ProgramPageResponse>, ProblemHttpResult>> GetProgramsAsync(
        AppDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = DefaultPageSize
    )
    {
        if(!IsValidPaging(page, pageSize))
        {
            return ProblemResults.Invalid(
                code: PagingInvalidCode,
                detail: FormattableString.Invariant($"Page must be positive and page size must be between 1 and {MaxPageSize}.")
            );
        }
        int total = await db.Programs.CountAsync(cancellationToken);
        IQueryable<ScienceProgram> ordered = db.Programs.AsNoTracking().OrderBy(p => p.Name).ThenBy(p => p.Id);
        IQueryable<ScienceProgram> paged = ordered.Skip((page - 1) * pageSize).Take(pageSize);
        List<ProgramResponse> items = await Project(paged).ToListAsync(cancellationToken);
        return TypedResults.Ok(new ProgramPageResponse(items, page, pageSize, total));

        static bool IsValidPaging(int page, int pageSize)
        {
            return page >= 1 && pageSize is >= 1 and <= MaxPageSize && page <= int.MaxValue / pageSize;
        }
    }
    private static async Task<Results<Ok<ProgramResponse>, ProblemHttpResult>> GetProgramAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        ProgramResponse? program = await Project(db.Programs.AsNoTracking().Where(p => p.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return program is null ? ProblemResults.NotFound(ProgramNotFoundCode, "Program", id) : TypedResults.Ok(program);
    }

    public static IEndpointRouteBuilder MapProgramsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/programs").WithTags("Programs");
        group.MapGet("/", GetProgramsAsync);
        group.MapGet("/{id:int}", GetProgramAsync);
        return app;
    }
}