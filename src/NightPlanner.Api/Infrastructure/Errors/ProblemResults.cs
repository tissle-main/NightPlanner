using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Domain.Common;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Infrastructure.Errors;

internal static class ProblemResults
{
    public const string ValidationFailedCode = "validation_failed";
    public const string CycleExtension = "cycle";
    public const string ErrorsExtension = "errors";
    public const string PlanConflictCode = "plan_conflict";
    public const string ViolationsExtension = "violations";
    public const string TooNotPlaceableCode = "too_not_placeable";
    public const string TelescopesExtension = "telescopes";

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
    public static ProblemHttpResult Malformed(string code, string detail)
    {
        return Create(StatusCodes.Status400BadRequest, "The request body is malformed", code, detail);
    }
    public static ProblemHttpResult TooLarge(string code, string detail)
    {
        return Create(StatusCodes.Status413PayloadTooLarge, "The request body is too large", code, detail);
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