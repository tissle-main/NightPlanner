using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

internal sealed class ChangeDependenciesValidator : AbstractValidator<ChangeDependenciesRequest>
{
    public ChangeDependenciesValidator()
    {
        RuleFor(r => r.Dependencies).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<ChangeDependenciesRequest, RequestedDependency> dependencyRule = RuleForEach(r => r.Dependencies).NotNull();
        dependencyRule.WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<ChangeDependenciesRequest, RequestedDependency> referenceRule = dependencyRule.Must(d =>
        {
            return d is null || d.ObservationBlockId is not null;
        });
        referenceRule.WithErrorCode(RequestErrors.FieldRequiredCode);
        referenceRule.WithMessage("A dependency must name an observation block ID.");
    }
}