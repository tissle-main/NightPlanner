using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Infrastructure.Errors;

internal static class ProblemResults
{
    public const string ValidationFailedCode = "validation_failed";
    public const string CycleExtension = "cycle";
    public const string ErrorsExtension = "errors";

    private static ProblemHttpResult Create(
        int statusCode,
        string title,
        string code,
        string detail,
        Dictionary<string, object?>? extensions = null
    )
    {
        extensions ??= [];
        extensions[DomainExceptionHandler.CodeExtension] = code;
        return TypedResults.Problem(
            detail: detail,
            statusCode: statusCode,
            title: title,
            type: DomainExceptionHandler.ToType(code).ToString(),
            extensions: extensions
        );
    }
    public static ProblemHttpResult NotFound(string code, string entity, int id)
    {
        return NotFound(code, entity, id.ToString(CultureInfo.InvariantCulture));
    }
    public static ProblemHttpResult NotFound(string code, string entity, string id)
    {
        string detail = $"{entity} {id} was not found.";
        return Create(StatusCodes.Status404NotFound, $"{entity} not found", code, detail);
    }
    public static ProblemHttpResult Invalid(string code, string detail)
    {
        return Create(StatusCodes.Status422UnprocessableEntity, "The request is invalid", code, detail);
    }
    public static ProblemHttpResult Conflict(string code, string detail)
    {
        return Create(StatusCodes.Status409Conflict, "The request conflicts with the current state", code, detail);
    }
    public static ProblemHttpResult ValidationFailed(IReadOnlyList<RequestError> errors)
    {
        return Create(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "The request is invalid",
            code: ValidationFailedCode,
            detail: "See the errors list.",
            extensions: new Dictionary<string, object?>
            {
                [ErrorsExtension] = errors,
            }
        );
    }
    public static ProblemHttpResult DependencyCycle(IReadOnlyList<string> cycle)
    {
        return Create(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "Dependencies form a cycle",
            code: ErrorCodes.DependencyCycle,
            detail: $"Dependency cycle: {string.Join(" -> ", cycle)}.",
            extensions: new Dictionary<string, object?>
            {
                [CycleExtension] = cycle,
            }
        );
    }
}