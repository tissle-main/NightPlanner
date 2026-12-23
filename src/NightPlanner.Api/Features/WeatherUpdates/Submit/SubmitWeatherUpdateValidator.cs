using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.WeatherUpdates.Submit;

internal sealed class SubmitWeatherUpdateValidator : AbstractValidator<SubmitWeatherUpdateRequest>
{
    #region Static
    private static bool HasAllowedSize(IReadOnlyList<ForecastHour?>? hours)
    {
        return hours is null || hours.Count is >= 1 and <= SubmitWeatherUpdateRequest.MaxHours;
    }
    private static void ValidateHour(InlineValidator<ForecastHour?> hour)
    {
        hour.RuleFor(h => h!.Start).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.CloudCover).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.Seeing).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.Humidity).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        hour.RuleFor(h => h!.WindSpeed).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
    }
    #endregion

    #region Instance
    public SubmitWeatherUpdateValidator()
    {
        RuleFor(r => r.UpdateId).Must(id => id is not null && id != Guid.Empty).WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(r => r.Hours).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);

        string size = FormattableString.Invariant($"An update must have from 1 to {SubmitWeatherUpdateRequest.MaxHours} hours.");
        RuleFor(r => r.Hours).Must(HasAllowedSize).WithErrorCode(WeatherUpdateCodes.HoursSizeInvalid).WithMessage(size);

        InlineValidator<ForecastHour?> hour = [];
        ValidateHour(hour);
        When(r => HasAllowedSize(r.Hours), void() =>
        {
            RuleForEach(r => r.Hours).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode).SetValidator(hour);
        });
    }
    #endregion
}