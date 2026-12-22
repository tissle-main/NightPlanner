using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace NightPlanner.Api.Infrastructure.Errors;

internal static class ProblemResults
{
    private static ProblemHttpResult Create(int statusCode, string title, string code, string detail)
    {
        Dictionary<string, object?> extensions = new()
        {
            [DomainExceptionHandler.CodeExtension] = code,
        };
        return TypedResults.Problem(detail: detail, statusCode: statusCode, title: title, extensions: extensions);
    }
    public static ProblemHttpResult NotFound(string code, string entity, int id)
    {
        string detail = string.Create(CultureInfo.InvariantCulture, $"{entity} {id} was not found.");
        return Create(StatusCodes.Status404NotFound, $"{entity} not found", code, detail);
    }
    public static ProblemHttpResult Invalid(string code, string detail)
    {
        return Create(StatusCodes.Status422UnprocessableEntity, "The request is invalid", code, detail);
    }
}