using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.Series.Submit;

/// <summary>Validates that a series has all the required fields.</summary>
internal sealed class SubmitSeriesValidator : AbstractValidator<SubmitSeriesRequest>
{
    /// <summary>Defines the validation rules.</summary>
    public SubmitSeriesValidator()
    {
        RuleFor(r => r.TargetId).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.DurationMinutes).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.RequiredCapabilities).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.MaxCloudCover).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.MaxSeeing).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.Instances).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.PeriodNights).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.ToleranceNights).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.AnchorNight).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
    }
}