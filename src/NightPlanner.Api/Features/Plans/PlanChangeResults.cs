using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.Plans;

internal static class PlanChangeResults
{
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