using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Features.Availability;

/// <summary>Validates the parameters of the search for free time.</summary>
internal sealed class AvailabilityQueryValidator : AbstractValidator<AvailabilityQuery>
{
    /// <summary>Defines the validation rules.</summary>
    public AvailabilityQueryValidator()
    {
        RuleFor(q => q.MinDuration).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(q => q.From).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(q => q.To).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(q => q.MinDuration).InclusiveBetween(1, AvailabilityQuery.MaxDurationMinutes).WithErrorCode(AvailabilityCodes.DurationInvalid);
        RuleFor(q => q.MaxCloudCover).InclusiveBetween(Limits.PercentMin, Limits.PercentMax).WithErrorCode(ErrorCodes.ObMaxCloudCoverInvalid);
        RuleFor(q => q.MaxSeeing).GreaterThan(0m).WithErrorCode(ErrorCodes.ObMaxSeeingInvalid);
        RuleFor(q => q.Limit).InclusiveBetween(1, AvailabilityQuery.MaxLimit).WithErrorCode(AvailabilityCodes.LimitInvalid);
    }
}