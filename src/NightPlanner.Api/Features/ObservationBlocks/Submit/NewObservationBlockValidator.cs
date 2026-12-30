using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Validates one block of a batch.</summary>
internal sealed class NewObservationBlockValidator : AbstractValidator<NewObservationBlock>
{
    /// <summary>Defines the validation rules.</summary>
    public NewObservationBlockValidator()
    {
        IRuleBuilderOptions<NewObservationBlock, string?> clientKeyRule = RuleFor(b => b.ClientKey).Must(key =>
        {
            return key is null || (!string.IsNullOrWhiteSpace(key) && key.Length <= Limits.IdentifierMaxLength);
        });
        clientKeyRule.WithErrorCode(ObservationBlockCodes.ClientKeyInvalid);
        clientKeyRule.WithMessage(
            errorMessage: FormattableString.Invariant($"A client key must not be blank or longer than {Limits.IdentifierMaxLength} characters.")
        );
        RuleFor(b => b.TargetId).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(b => b.DurationMinutes).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(b => b.RequiredCapabilities).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(b => b.MaxCloudCover).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(b => b.MaxSeeing).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<NewObservationBlock, NewDependency> dependencyRule = RuleForEach(b => b.Dependencies).NotNull();
        dependencyRule.WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<NewObservationBlock, NewDependency> referenceRule = dependencyRule.Must(d =>
        {
            return d is null || (d.ClientKey is null) != (d.ObservationBlockId is null);
        });
        referenceRule.WithErrorCode(ObservationBlockCodes.DependencyReferenceInvalid);
        referenceRule.WithMessage("A dependency must name either a client key or an observation block ID.");
    }
}