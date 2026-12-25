using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.MoonData;

internal sealed class SubmitMoonDataValidator : AbstractValidator<SubmitMoonDataRequest>
{
    #region Static
    private static bool HasAllowedSize(IReadOnlyList<MoonDataHour?>? hours)
    {
        return hours is null || hours.Count is >= 1 and <= SubmitMoonDataRequest.MaxHours;
    }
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