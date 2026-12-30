using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.NightConfigurations.Change;

/// <summary>Result of changing a configuration.</summary>
/// <param name="Configuration">New configuration; null when nothing was changed.</param>
/// <param name="Violations">Assignments of the published plan that would become impossible.</param>
/// <param name="Errors">Errors in the request.</param>
internal sealed record ConfigurationOutcome(
    NightConfigurationResponse? Configuration,
    IReadOnlyList<RuleViolation> Violations,
    IReadOnlyList<RequestError> Errors
)
{
    #region Static
    /// <summary>The night does not exist.</summary>
    public static ConfigurationOutcome NotFound { get; } = new(Configuration: null, [], []);

    /// <summary>The configuration was changed.</summary>
    /// <param name="configuration">New configuration.</param>
    /// <returns>Result with the new configuration.</returns>
    public static ConfigurationOutcome Changed(NightConfigurationResponse configuration)
    {
        return new ConfigurationOutcome(configuration, [], []);
    }

    /// <summary>The published plan does not allow the change.</summary>
    /// <param name="violations">Broken rules.</param>
    /// <returns>Result with the broken rules.</returns>
    public static ConfigurationOutcome Violated(IReadOnlyList<RuleViolation> violations)
    {
        return new ConfigurationOutcome(Configuration: null, violations, []);
    }

    /// <summary>The request has errors.</summary>
    /// <param name="errors">Errors in the request.</param>
    /// <returns>Result with the errors.</returns>
    public static ConfigurationOutcome Invalid(IReadOnlyList<RequestError> errors)
    {
        return new ConfigurationOutcome(Configuration: null, [], errors);
    }
    #endregion
}