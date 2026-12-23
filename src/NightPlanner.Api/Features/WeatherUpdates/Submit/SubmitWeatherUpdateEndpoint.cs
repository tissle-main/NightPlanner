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

internal static partial class SubmitWeatherUpdateEndpoint
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Accepted weather update {UpdateId} for site {SiteId}: {Hours} hours")]
    private static partial void LogAccepted(ILogger logger, Guid updateId, int siteId, int hours);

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