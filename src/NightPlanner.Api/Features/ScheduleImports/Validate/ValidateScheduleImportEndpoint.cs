using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Planning.ScheduleImports;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal static class ValidateScheduleImportEndpoint
{
    private const long MaxBodyBytes = 64 * 1024 * 1024;
    public const int MaxRecords = 200_000;
    public const int DefaultLimit = 1000;
    public const int MaxLimit = 10_000;

    private static async Task<List<ImportRecord>> ReadAsync(
        Stream body,
        JsonSerializerOptions options,
        CancellationToken cancellationToken
    )
    {
        List<ImportRecord> records = [];
        await foreach(ImportedRecord? item in JsonSerializer.DeserializeAsyncEnumerable<ImportedRecord>(body, options, cancellationToken))
        {
            records.Add(new ImportRecord(records.Count, item?.ObId, item?.TelescopeId, item?.InstrumentId, item?.Start, item?.End));
            if(records.Count > MaxRecords)
            {
                //One extra record is enough to reject the import, the rest is not read.
                break;
            }
        }
        return records;
    }
    private static async Task<Results<Ok<ImportReportResponse>, ProblemHttpResult>> ValidateAsync(
        HttpRequest request,
        IOptions<HttpJsonOptions> json,
        ValidateScheduleImportHandler handler,
        CancellationToken cancellationToken,
        int limit = DefaultLimit
    )
    {
        if(limit is < 1 or > MaxLimit)
        {
            return ProblemResults.Invalid(
                code: ScheduleImportCodes.LimitInvalid,
                detail: FormattableString.Invariant($"Limit must be between 1 and {MaxLimit}.")
            );
        }
        List<ImportRecord> records;
        try
        {
            records = await ReadAsync(request.Body, json.Value.SerializerOptions, cancellationToken);
        }
        catch(JsonException exception)
        {
            return ProblemResults.Malformed(ScheduleImportCodes.JsonInvalid, $"The body is not a valid array of records: {exception.Message}");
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
        if(records.Count > MaxRecords)
        {
            return ProblemResults.Invalid(
                code: ScheduleImportCodes.SizeInvalid,
                detail: FormattableString.Invariant($"An import must contain at most {MaxRecords} records.")
            );
        }
        return TypedResults.Ok(await handler.HandleAsync(records, limit, cancellationToken));
    }

    public static IEndpointRouteBuilder MapValidateScheduleImport(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/schedule-imports/validate", ValidateAsync);
        endpoint.WithTags("Schedule imports");

        //The largest import takes 22 MB, or 29 MB when indented, which is too close to the default limit of 30 MB.
        endpoint.WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));
        endpoint.Accepts<IReadOnlyList<ImportedRecord>>("application/json");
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