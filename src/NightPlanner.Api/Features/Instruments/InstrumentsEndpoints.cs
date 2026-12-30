using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Instruments;

/// <summary>Endpoints for reading instruments.</summary>
internal static class InstrumentsEndpoints
{
    /// <summary>The instrument does not exist.</summary>
    public const string InstrumentNotFoundCode = "instrument_not_found";

    /// <summary>Selects the fields of the response in the database query.</summary>
    /// <param name="instruments">Instruments to select from.</param>
    /// <returns>Query of the responses.</returns>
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

    /// <summary>Returns all the instruments.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the instruments.</returns>
    private static async Task<Ok<List<InstrumentResponse>>> GetInstrumentsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<Instrument> ordered = db.Instruments.AsNoTracking().OrderBy(i => i.SiteId).ThenBy(i => i.Id);
        List<InstrumentResponse> instruments = await Project(ordered).ToListAsync(cancellationToken);
        return TypedResults.Ok(instruments);
    }

    /// <summary>Returns one instrument.</summary>
    /// <param name="id">Identifier of the instrument.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the instrument, or an error response.</returns>
    private static async Task<Results<Ok<InstrumentResponse>, ProblemHttpResult>> GetInstrumentAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        InstrumentResponse? instrument = await Project(db.Instruments.AsNoTracking().Where(i => i.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return instrument is null ? ProblemResults.NotFound(InstrumentNotFoundCode, "Instrument", id) : TypedResults.Ok(instrument);
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapInstrumentsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/instruments").WithTags("Instruments");
        group.MapGet("/", GetInstrumentsAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetInstrumentAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}