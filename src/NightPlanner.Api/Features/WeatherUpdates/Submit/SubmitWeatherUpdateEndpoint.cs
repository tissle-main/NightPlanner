using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Features.WeatherUpdates.Submit;

/// <summary>Endpoint that accepts a new forecast.</summary>
internal static partial class SubmitWeatherUpdateEndpoint
{
    /// <summary>Logs an accepted update.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="updateId">Identifier of the update.</param>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="hours">Number of hours.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Accepted weather update {UpdateId} for site {SiteId}: {Hours} hours")]
    private static partial void LogAccepted(ILogger logger, Guid updateId, int siteId, int hours);

    /// <summary>Returns the errors of all the hours.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="hours">Hours to convert.</param>
    /// <returns>The errors of all the hours.</returns>
    private static List<RequestError> FindErrors(int siteId, IReadOnlyList<ForecastHour> hours)
    {
        List<RequestError> errors = [];
        HashSet<DateTimeOffset> starts = [];
        for(int i = 0; i < hours.Count; i++)
        {
            string path = FormattableString.Invariant($"hours[{i}]");
            try
            {
                hours[i].ToForecast(siteId);
            }
            catch(DomainException exception)
            {
                errors.Add(new RequestError(path, exception.Code, exception.Message));
                continue;
            }
            if(!starts.Add(hours[i].Start!.Value))
            {
                errors.Add(new RequestError(path, WeatherUpdateCodes.HourDuplicate, "The update already has a forecast for this hour."));
            }
        }
        return errors;
    }

    /// <summary>Validates the update and puts it into the job queue; a repeated update is not processed again.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="queue">Queue of background jobs.</param>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 202 with the state of the update, or an error response.</returns>
    private static async Task<Results<Accepted<WeatherUpdateResponse>, ProblemHttpResult>> SubmitAsync(
        int siteId,
        SubmitWeatherUpdateRequest request,
        IValidator<SubmitWeatherUpdateRequest> validator,
        AppDbContext db,
        JobQueue queue,
        ILogger<WeatherUpdatePayload> logger,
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
        WeatherUpdatePayload payload = new(siteId, request.Hours!.OfType<ForecastHour>().ToList());
        List<RequestError> errors = FindErrors(siteId, payload.Hours);
        if(errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(errors);
        }
        BackgroundJob job = await queue.EnqueueAsync(
            id: request.UpdateId!.Value,
            type: JobTypes.WeatherUpdate,
            partitionKey: FormattableString.Invariant($"site:{siteId}"),
            payload: JsonSerializer.Serialize(payload, JsonSerializerOptions.Web),
            cancellationToken: cancellationToken
        );
        if(!IsSameUpdate(job, payload))
        {
            return ProblemResults.Invalid(WeatherUpdateCodes.IdReused, "The identifier was already used for another update.");
        }
        LogAccepted(logger, job.Id, siteId, payload.Hours.Count);
        return TypedResults.Accepted(WeatherUpdateEndpoint.PathOf(job.Id), job.ToResponse());

        static bool IsSameUpdate(BackgroundJob stored, WeatherUpdatePayload sent)
        {
            return stored.Type == JobTypes.WeatherUpdate && stored.ReadPayload().IsSameAs(sent);
        }
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSubmitWeatherUpdate(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/sites/{siteId:int}/weather-updates", SubmitAsync);
        endpoint.WithTags("Weather updates");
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