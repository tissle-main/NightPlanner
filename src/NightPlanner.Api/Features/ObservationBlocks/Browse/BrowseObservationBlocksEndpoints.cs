using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks.Browse;

/// <summary>Endpoints for reading observation blocks.</summary>
internal static class BrowseObservationBlocksEndpoints
{
    /// <summary>Returns a page of the blocks that match the query.</summary>
    /// <param name="query">Parameters of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
    private static async Task<Results<Ok<PageResponse<ObservationBlockResponse>>, ProblemHttpResult>> GetBlocksAsync(
        [AsParameters] ObservationBlockQuery query,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        if(!PageRequest.IsValid(query.Page, query.PageSize))
        {
            return PageRequest.Invalid();
        }
        IQueryable<ObservationBlock> blocks = db.ObservationBlocks.AsNoTracking();
        if(query.ProgramId is int programId)
        {
            blocks = blocks.Where(o => o.ProgramId == programId);
        }
        if(query.TargetId is int targetId)
        {
            blocks = blocks.Where(o => o.TargetId == targetId);
        }
        if(query.TimeCritical is bool timeCritical)
        {
            blocks = blocks.Where(o => (o.EarliestStart != null || o.SeriesId != null) == timeCritical);
        }
        if(query.Status is not null)
        {
            if(EnumNames.Parse<ObservationBlockStatus>(query.Status) is not ObservationBlockStatus status)
            {
                return ProblemResults.Invalid(ObservationBlockCodes.StatusFilterInvalid, $"Unknown status '{query.Status}'.");
            }
            blocks = blocks.Where(o => o.Status == status);
        }
        if(query.SatisfiableBy is int instrumentId)
        {
            IQueryable<IReadOnlyList<string>> requested = db.Instruments.Where(i => i.Id == instrumentId).Select(i => i.Capabilities);
            IReadOnlyList<string>? capabilities = await requested.SingleOrDefaultAsync(cancellationToken);
            if(capabilities is null)
            {
                return ProblemResults.NotFound(InstrumentsEndpoints.InstrumentNotFoundCode, "Instrument", instrumentId);
            }
            List<string> available = capabilities.ToList();
            blocks = blocks.Where(o => o.RequiredCapabilities.All(c => available.Contains(c)));
        }
        if(ObservationBlockSort.Apply(blocks, query.Sort) is not IQueryable<ObservationBlock> sorted)
        {
            return ProblemResults.Invalid(
                code: ObservationBlockCodes.SortInvalid,
                detail: $"Sort must be one of {ObservationBlockSort.Fields}, optionally prefixed with '{ObservationBlockSort.DescendingPrefix}'."
            );
        }
        int total = await blocks.CountAsync(cancellationToken);
        IQueryable<ObservationBlock> paged = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        List<ObservationBlockResponse> items = await paged.ToResponses().ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<ObservationBlockResponse>(items, query.Page, query.PageSize, total));
    }

    /// <summary>Returns one block.</summary>
    /// <param name="id">Identifier of the observation block.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the observation block, or an error response.</returns>
    private static async Task<Results<Ok<ObservationBlockResponse>, ProblemHttpResult>> GetBlockAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        IQueryable<ObservationBlock> requested = db.ObservationBlocks.AsNoTracking().Where(o => o.Id == id);
        ObservationBlockResponse? block = await requested.ToResponses().SingleOrDefaultAsync(cancellationToken);
        return block is null ? ProblemResults.NotFound(ObservationBlockCodes.NotFound, "Observation block", id) : TypedResults.Ok(block);
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapBrowseObservationBlocks(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/observation-blocks").WithTags("Observation blocks");
        RouteHandlerBuilder list = group.MapGet("/", GetBlocksAsync);
        list.ProducesProblem(StatusCodes.Status404NotFound);
        list.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetBlockAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}