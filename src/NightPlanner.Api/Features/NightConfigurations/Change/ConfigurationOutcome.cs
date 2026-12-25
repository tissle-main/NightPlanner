using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.NightConfigurations.Change;

internal sealed record ConfigurationOutcome(
    NightConfigurationResponse? Configuration,
    IReadOnlyList<RuleViolation> Violations,
    IReadOnlyList<RequestError> Errors
)
{
    #region Static
    public static ConfigurationOutcome NotFound { get; } = new(Configuration: null, [], []);

    public static ConfigurationOutcome Changed(NightConfigurationResponse configuration)
    {
        return new ConfigurationOutcome(configuration, [], []);
    }
    public static ConfigurationOutcome Violated(IReadOnlyList<RuleViolation> violations)
    {
        return new ConfigurationOutcome(Configuration: null, violations, []);
    }
    public static ConfigurationOutcome Invalid(IReadOnlyList<RequestError> errors)
    {
        return new ConfigurationOutcome(Configuration: null, [], errors);
    }
    #endregion
}