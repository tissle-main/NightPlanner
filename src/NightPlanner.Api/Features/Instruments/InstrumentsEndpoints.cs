using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Instruments;

internal static class InstrumentsEndpoints
{
    public const string InstrumentNotFoundCode = "instrument_not_found";

    private static IQueryable<InstrumentResponse> Project(IQueryable<Instrument> instruments)
    {
        return instruments.Select(
            i => new InstrumentResponse(
                Id: i.Id,
                SiteId: i.SiteId,
                Name: i.Name,
                Capabilities: i.Capabilities,
                TelescopeIds: i.Compatibilities.Select(c => c.TelescopeId).OrderBy(id => id).ToList()
            )
        );
    }
    private static async Task<Ok<List<InstrumentResponse>>> GetInstrumentsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<Instrument> ordered = db.Instruments.AsNoTracking().OrderBy(i => i.SiteId).ThenBy(i => i.Id);
        List<InstrumentResponse> instruments = await Project(ordered).ToListAsync(cancellationToken);
        return TypedResults.Ok(instruments);
    }
    private static async Task<Results<Ok<InstrumentResponse>, ProblemHttpResult>> GetInstrumentAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        InstrumentResponse? instrument = await Project(db.Instruments.AsNoTracking().Where(i => i.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return instrument is null ? ProblemResults.NotFound(InstrumentNotFoundCode, "Instrument", id) : TypedResults.Ok(instrument);
    }

    public static IEndpointRouteBuilder MapInstrumentsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/instruments").WithTags("Instruments");
        group.MapGet("/", GetInstrumentsAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetInstrumentAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}