using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Result of publishing or changing a plan.</summary>
/// <param name="Plan">Plan after the change; null when nothing was changed.</param>
/// <param name="Violations">Rules that the plan would break.</param>
/// <param name="Errors">Errors in the request.</param>
internal sealed record PlanChangeOutcome(
    PlanResponse? Plan,
    IReadOnlyList<RuleViolation> Violations,
    IReadOnlyList<RequestError> Errors
)
{
    #region Static
    /// <summary>The plan does not exist.</summary>
    public static PlanChangeOutcome NotFound { get; } = new(Plan: null, [], []);

    /// <summary>The plan was changed.</summary>
    /// <param name="plan">Plan after the change.</param>
    /// <returns>Result with the changed plan.</returns>
    public static PlanChangeOutcome Changed(PlanResponse plan)
    {
        return new PlanChangeOutcome(plan, [], []);
    }

    /// <summary>The rules do not allow the change.</summary>
    /// <param name="violations">Broken rules.</param>
    /// <returns>Result with the broken rules.</returns>
    public static PlanChangeOutcome Violated(IReadOnlyList<RuleViolation> violations)
    {
        return new PlanChangeOutcome(Plan: null, violations, []);
    }

    /// <summary>The request has errors.</summary>
    /// <param name="errors">Errors in the request.</param>
    /// <returns>Result with the errors.</returns>
    public static PlanChangeOutcome Invalid(IReadOnlyList<RequestError> errors)
    {
        return new PlanChangeOutcome(Plan: null, [], errors);
    }
    #endregion
}