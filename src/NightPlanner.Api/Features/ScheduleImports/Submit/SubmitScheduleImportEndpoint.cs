using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.ScheduleImports.Validate;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports.Submit;

internal static class SubmitScheduleImportEndpoint
{
    private const long MaxBodyBytes = 256 * 1024 * 1024;
    private const string PartitionKey = "schedule-import";

    private static async Task<Results<Accepted<JobResponse>, ProblemHttpResult>> SubmitAsync(
        HttpRequest request,
        ImportFileStore files,
        JobQueue queue,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        string policy = ImportPolicies.RejectAll,
        int limit = ValidateScheduleImportEndpoint.DefaultLimit
    )
    {
        if(ImportPolicies.Find(policy) is null)
        {
            return ProblemResults.Invalid(ScheduleImportCodes.PolicyUnknown, $"Policy must be one of: {string.Join(", ", ImportPolicies.Names)}.");
        }
        if(limit is < 1 or > ValidateScheduleImportEndpoint.MaxLimit)
        {
            return ProblemResults.Invalid(
                code: ScheduleImportCodes.LimitInvalid,
                detail: FormattableString.Invariant($"Limit must be between 1 and {ValidateScheduleImportEndpoint.MaxLimit}.")
            );
        }
        await files.DeleteAbandonedAsync(cancellationToken);
        Guid jobId = Guid.CreateVersion7(timeProvider.GetUtcNow());
        try
        {
            await files.SaveAsync(jobId, request.Body, cancellationToken);
        }
        catch(BadHttpRequestException exception) when(exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return ProblemResults.TooLarge(
                code: ScheduleImportCodes.BodyTooLarge,
                detail: FormattableString.Invariant($"The body must not be larger than {MaxBodyBytes} bytes.")
            );
        }
        catch(BadHttpRequestException exception)
        {
            return ProblemResults.Malformed(ScheduleImportCodes.BodyUnreadable, $"The body could not be read: {exception.Message}");
        }

        //Not cancellable: once the file is complete, it must either get a job or be deleted.
        try
        {
            //One partition for all imports: they run one by one, so nothing else changes the archive while a file is compared with it.
            BackgroundJob job = await queue.EnqueueAsync(
                id: jobId,
                type: JobTypes.ScheduleImport,
                partitionKey: PartitionKey,
                payload: JsonSerializer.Serialize(new ImportPayload(policy, limit), JsonSerializerOptions.Web),
                cancellationToken: CancellationToken.None
            );
            return TypedResults.Accepted(JobsFeature.PathOf(job.Id), JobResponse.From(job));
        }
        catch
        {
            files.Delete(jobId);
            throw;
        }
    }

    public static IEndpointRouteBuilder MapSubmitScheduleImport(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/schedule-imports", SubmitAsync);
        endpoint.WithTags("Schedule imports");
        endpoint.WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));
        endpoint.Accepts<IReadOnlyList<ImportedRecord>>("application/json", "application/x-ndjson");
        endpoint.ProducesProblem(StatusCodes.Status400BadRequest);
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status413PayloadTooLarge);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}