using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

internal sealed class CreateMaintenanceWindowValidator : AbstractValidator<CreateMaintenanceWindowRequest>
{
    public CreateMaintenanceWindowValidator()
    {
        RuleFor(r => r.Start).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.End).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
    }
}