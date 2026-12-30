using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.MoonData;

/// <summary>Validates the size and completeness of Moon data.</summary>
internal sealed class SubmitMoonDataValidator : AbstractValidator<SubmitMoonDataRequest>
{
    #region Static
    /// <summary>Tells whether the number of hours is within the limits; a missing list has an error of its own.</summary>
    /// <param name="hours">Hours of the request; null when the list is missing.</param>
    /// <returns><c>true</c> if the number of hours is within the limits; otherwise, <c>false</c>.</returns>
    private static bool HasAllowedSize(IReadOnlyList<MoonDataHour?>? hours)
    {
        return hours is null || hours.Count is >= 1 and <= SubmitMoonDataRequest.MaxHours;
    }

    /// <summary>Requires all the fields of an hour.</summary>
    /// <param name="hour">Validator of one hour to which the rules are added.</param>
    private static void ValidateHour(InlineValidator<MoonDataHour?> hour)
    {
        hour.RuleFor(h => h!.Start).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.MoonUp).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.Illumination).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.RightAscensionDeg).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.DeclinationDeg).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
    }
    #endregion

    #region Instance
    /// <summary>Defines the validation rules.</summary>
    public SubmitMoonDataValidator()
    {
        RuleFor(r => r.Hours).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);

        string size = FormattableString.Invariant($"A request must have from 1 to {SubmitMoonDataRequest.MaxHours} hours.");
        RuleFor(r => r.Hours).Must(HasAllowedSize).WithErrorCode(MoonDataCodes.HoursSizeInvalid).WithMessage(size);

        InlineValidator<MoonDataHour?> hour = [];
        ValidateHour(hour);
        When(r => HasAllowedSize(r.Hours), void() =>
        {
            RuleForEach(r => r.Hours).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode).SetValidator(hour);
        });
    }
    #endregion
}