using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Converts the results of plan changes to HTTP responses.</summary>
internal static class PlanChangeResults
{
    /// <summary>Returns the plan or the error that matches the result.</summary>
    /// <param name="outcome">Result of the change.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <returns>Response 200 with the plan, or an error response.</returns>
    public static Results<Ok<PlanResponse>, ProblemHttpResult> ToResult(this PlanChangeOutcome outcome, Guid planId)
    {
        if(outcome.Plan is not null)
        {
            return TypedResults.Ok(outcome.Plan);
        }
        if(outcome.Errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(outcome.Errors);
        }
        if(outcome.Violations.Count > 0)
        {
            return ProblemResults.PlanConflict(outcome.Violations);
        }
        return ProblemResults.NotFound(PlanCodes.NotFound, "Plan", planId.ToString());
    }
}