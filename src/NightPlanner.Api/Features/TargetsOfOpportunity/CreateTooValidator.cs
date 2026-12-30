using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Validates a target of opportunity.</summary>
internal sealed class CreateTooValidator : AbstractValidator<CreateTooRequest>
{
    #region Static
    /// <summary>Tells whether the window is short enough; a missing bound has an error of its own.</summary>
    /// <param name="request">Request to validate.</param>
    /// <returns><c>true</c> if the window is short enough; otherwise, <c>false</c>.</returns>
    private static bool HasUrgentWindow(CreateTooRequest request)
    {
        return request.Deadline - request.WindowStart is not TimeSpan window || window <= TimeSpan.FromDays(CreateTooRequest.MaxWindowDays);
    }
    #endregion

    #region Instance
    /// <summary>Defines the validation rules.</summary>
    public CreateTooValidator()
    {
        RuleFor(r => r.TargetId).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.DurationMinutes).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.RequiredCapabilities).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.MaxCloudCover).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.MaxSeeing).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.WindowStart).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.Deadline).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);

        IRuleBuilderOptions<CreateTooRequest, CreateTooRequest> window = RuleFor(r => r).Must(HasUrgentWindow);
        window.OverridePropertyName(nameof(CreateTooRequest.Deadline)).WithErrorCode(TooCodes.WindowTooLong);
        window.WithMessage(FormattableString.Invariant($"The window must not be longer than {CreateTooRequest.MaxWindowDays} days."));
    }
    #endregion
}