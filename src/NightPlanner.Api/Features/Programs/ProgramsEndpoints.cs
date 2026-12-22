using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Programs;

internal static class ProgramsEndpoints
{
    public const string ProgramNotFoundCode = "program_not_found";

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
    private static async Task<Results<Ok<PageResponse<ProgramResponse>>, ProblemHttpResult>> GetProgramsAsync(
        AppDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = PageRequest.DefaultPageSize
    )
    {
        if(!PageRequest.IsValid(page, pageSize))
        {
            return PageRequest.Invalid();
        }
        int total = await db.Programs.CountAsync(cancellationToken);
        IQueryable<ScienceProgram> ordered = db.Programs.AsNoTracking().OrderBy(p => p.Name).ThenBy(p => p.Id);
        IQueryable<ScienceProgram> paged = ordered.Skip((page - 1) * pageSize).Take(pageSize);
        List<ProgramResponse> items = await Project(paged).ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<ProgramResponse>(items, page, pageSize, total));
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
        RouteHandlerBuilder list = group.MapGet("/", GetProgramsAsync);
        list.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetProgramAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}