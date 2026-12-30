using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Moon;

namespace NightPlanner.Api.Features.MoonData;

/// <summary>Endpoint that receives data about the Moon.</summary>
internal static class SubmitMoonDataEndpoint
{
    /// <summary>Converts the hours and collects the errors of all of them.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="hours">Hours to convert.</param>
    /// <param name="errors">List to which the errors are added.</param>
    /// <returns>The hours without errors.</returns>
    private static List<MoonHour> Convert(int siteId, IReadOnlyList<MoonDataHour?> hours, List<RequestError> errors)
    {
        List<MoonHour> converted = [];
        HashSet<DateTimeOffset> starts = [];
        for(int i = 0; i < hours.Count; i++)
        {
            string path = FormattableString.Invariant($"hours[{i}]");
            try
            {
                MoonHour hour = hours[i]!.ToDomain(siteId);
                converted.Add(hour);
                if(!starts.Add(hour.Start))
                {
                    errors.Add(new RequestError(path, MoonDataCodes.HourDuplicate, "The request already has data for this hour."));
                }
            }
            catch(DomainException exception)
            {
                errors.Add(new RequestError(path, exception.Code, exception.Message));
            }
        }
        return converted;
    }

    /// <summary>Validates and stores the data.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the numbers of stored hours, or an error response.</returns>
    private static async Task<Results<Ok<MoonDataResponse>, ProblemHttpResult>> SubmitAsync(
        int siteId,
        SubmitMoonDataRequest request,
        IValidator<SubmitMoonDataRequest> validator,
        AppDbContext db,
        SubmitMoonDataHandler handler,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        if(!await db.Sites.AnyAsync(s => s.Id == siteId, cancellationToken))
        {
            return ProblemResults.NotFound(SitesEndpoints.SiteNotFoundCode, "Site", siteId);
        }
        List<RequestError> errors = [];
        List<MoonHour> hours = Convert(siteId, request.Hours!, errors);
        if(errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(errors);
        }
        return TypedResults.Ok(await handler.HandleAsync(siteId, hours, cancellationToken));
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapMoonDataEndpoints(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/sites/{siteId:int}/moon-data", SubmitAsync);
        endpoint.WithTags("Moon data");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Operator);
        });
        return app;
    }
}