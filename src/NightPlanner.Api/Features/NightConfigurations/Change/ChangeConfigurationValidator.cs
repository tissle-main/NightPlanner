using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.NightConfigurations.Change;

internal sealed class ChangeConfigurationValidator : AbstractValidator<ChangeConfigurationRequest>
{
    #region Static
    private static bool NamesInstrumentsOnce(IReadOnlyList<RequestedInstallation>? installations)
    {
        List<int> named = (installations ?? []).Select(i => i?.InstrumentId).OfType<int>().ToList();
        return named.Distinct().Count() == named.Count;
    }
    #endregion

    #region Instance
    public ChangeConfigurationValidator()
    {
        IRuleBuilderOptions<ChangeConfigurationRequest, IReadOnlyList<RequestedInstallation>?> required = RuleFor(r => r.Installations).NotNull();
        required.WithErrorCode(RequestErrors.FieldRequiredCode).WithMessage("The list of installations is required; it can be empty.");

        IRuleBuilderOptions<ChangeConfigurationRequest, IReadOnlyList<RequestedInstallation>?> once = RuleFor(r => r.Installations).Must(
            i => NamesInstrumentsOnce(i)
        );
        once.WithErrorCode(ConfigurationCodes.InstrumentDuplicate).WithMessage("An instrument can be installed on one telescope only.");

        IRuleBuilderOptions<ChangeConfigurationRequest, RequestedInstallation> complete = RuleForEach(r => r.Installations).Must(
            i => i is { TelescopeId: not null, InstrumentId: not null }
        );
        complete.WithErrorCode(RequestErrors.FieldRequiredCode).WithMessage("An installation must have telescopeId and instrumentId.");
    }
    #endregion
}