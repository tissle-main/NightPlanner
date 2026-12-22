using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.Plans;

internal sealed record PlanChangeOutcome(
    PlanResponse? Plan,
    IReadOnlyList<RuleViolation> Violations,
    IReadOnlyList<RequestError> Errors
)
{
    #region Static
    public static PlanChangeOutcome NotFound { get; } = new(Plan: null, [], []);

    public static PlanChangeOutcome Changed(PlanResponse plan)
    {
        return new PlanChangeOutcome(plan, [], []);
    }
    public static PlanChangeOutcome Violated(IReadOnlyList<RuleViolation> violations)
    {
        return new PlanChangeOutcome(Plan: null, violations, []);
    }
    public static PlanChangeOutcome Invalid(IReadOnlyList<RequestError> errors)
    {
        return new PlanChangeOutcome(Plan: null, [], errors);
    }
    #endregion
}