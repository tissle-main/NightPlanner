using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

/// <summary>Validates that a maintenance window has both bounds.</summary>
internal sealed class CreateMaintenanceWindowValidator : AbstractValidator<CreateMaintenanceWindowRequest>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateMaintenanceWindowValidator()
    {
        RuleFor(r => r.Start).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.End).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
    }
}