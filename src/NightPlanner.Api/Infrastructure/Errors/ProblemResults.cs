using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Domain.Common;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Creates problem responses with machine-readable codes.</summary>
internal static class ProblemResults
{
    /// <summary>The request has errors in its fields.</summary>
    public const string ValidationFailedCode = "validation_failed";

    /// <summary>Name of the field with the blocks of a cycle.</summary>
    public const string CycleExtension = "cycle";

    /// <summary>Name of the field with the list of errors.</summary>
    public const string ErrorsExtension = "errors";

    /// <summary>The plan would break the rules.</summary>
    public const string PlanConflictCode = "plan_conflict";

    /// <summary>Name of the field with the broken rules.</summary>
    public const string ViolationsExtension = "violations";

    /// <summary>There is no place for the target of opportunity.</summary>
    public const string TooNotPlaceableCode = "too_not_placeable";

    /// <summary>Name of the field with the rejected telescopes.</summary>
    public const string TelescopesExtension = "telescopes";

    /// <summary>Creates a response with a code and additional fields.</summary>
    /// <param name="statusCode">HTTP status of the response.</param>
    /// <param name="title">Short title of the error.</param>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="detail">Explanation for the user.</param>
    /// <param name="extensions">Additional fields of the response; null when there are none.</param>
    /// <returns>The error response.</returns>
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

    /// <summary>Returns 404 for an entity with a numeric identifier.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="entity">Name of the kind of entity for the message.</param>
    /// <param name="id">Identifier that was not found.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult NotFound(string code, string entity, int id)
    {
        return NotFound(code, entity, id.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Returns 404 for an entity.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="entity">Name of the kind of entity for the message.</param>
    /// <param name="id">Identifier that was not found.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult NotFound(string code, string entity, string id)
    {
        string detail = $"{entity} {id} was not found.";
        return Create(StatusCodes.Status404NotFound, $"{entity} not found", code, detail);
    }

    /// <summary>Returns 400 for a body that cannot be read.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="detail">Explanation for the user.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult Malformed(string code, string detail)
    {
        return Create(StatusCodes.Status400BadRequest, "The request body is malformed", code, detail);
    }

    /// <summary>Returns 413 for a body that is too large.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="detail">Explanation for the user.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult TooLarge(string code, string detail)
    {
        return Create(StatusCodes.Status413PayloadTooLarge, "The request body is too large", code, detail);
    }

    /// <summary>Returns 422 for a single error in the request.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="detail">Explanation for the user.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult Invalid(string code, string detail)
    {
        return Create(StatusCodes.Status422UnprocessableEntity, "The request is invalid", code, detail);
    }

    /// <summary>Returns 409 for a request that the current state does not allow.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="detail">Explanation for the user.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult Conflict(string code, string detail)
    {
        return Create(StatusCodes.Status409Conflict, "The request conflicts with the current state", code, detail);
    }

    /// <summary>Returns 422 with a list of errors.</summary>
    /// <param name="errors">Errors in the request.</param>
    /// <returns>The error response.</returns>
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

    /// <summary>Returns 409 with the broken rules.</summary>
    /// <param name="violations">Broken rules.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult PlanConflict(IReadOnlyList<RuleViolation> violations)
    {
        return Create(
            statusCode: StatusCodes.Status409Conflict,
            title: "The plan violates the rules",
            code: PlanConflictCode,
            detail: "Nothing was changed. See the violations list.",
            extensions: new Dictionary<string, object?>
            {
                [ViolationsExtension] = violations.Select(v => new PlanViolation(v.Rule, v.BlockId, v.ConflictsWith, v.Message)).ToList(),
            }
        );
    }

    /// <summary>Returns 422 with the reason for each telescope.</summary>
    /// <param name="rejections">Telescopes that could not take the target, with the reasons.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult TooNotPlaceable(IReadOnlyList<TelescopeRejection> rejections)
    {
        return Create(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "The target of opportunity cannot be placed",
            code: TooNotPlaceableCode,
            detail: "No telescope of the site has a suitable interval. See the telescopes list.",
            extensions: new Dictionary<string, object?>
            {
                [TelescopesExtension] = rejections.Select(r => new TelescopeProblem(r.TelescopeId, r.NightDate, r.Reason)).ToList(),
            }
        );
    }

    /// <summary>Returns 422 with the blocks of the cycle.</summary>
    /// <param name="cycle">Blocks of the cycle in the order of the dependencies.</param>
    /// <returns>The error response.</returns>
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