using FluentValidation;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Validates the parameters of the utilization report.</summary>
internal sealed class TelescopeUtilizationQueryValidator : AbstractValidator<TelescopeUtilizationQuery>
{
    #region Static
    /// <summary>Tells whether the period has an allowed length; a missing bound has an error of its own.</summary>
    /// <param name="query">Parameters of the request.</param>
    /// <returns><c>true</c> if the period has an allowed length; otherwise, <c>false</c>.</returns>
    private static bool IsPeriodValid(TelescopeUtilizationQuery query)
    {
        return query.From is not DateOnly from
            || query.To is not DateOnly to
            || to.DayNumber - from.DayNumber is >= 1 and <= TelescopeUtilizationQuery.MaxPeriodDays;
    }
    #endregion

    /// <summary>Defines the validation rules.</summary>
    public TelescopeUtilizationQueryValidator()
    {
        RuleFor(q => q.From).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        RuleFor(q => q.To).NotNull().WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<TelescopeUtilizationQuery, DateOnly?> period = RuleFor(q => q.To).Must(
            predicate: static bool(TelescopeUtilizationQuery query, DateOnly? _) =>
            {
                return IsPeriodValid(query);
            }
        );
        period.WithErrorCode(ReportCodes.PeriodInvalid);
        period.WithMessage(FormattableString.Invariant(
            formattable: $"The period must end after it starts and last at most {TelescopeUtilizationQuery.MaxPeriodDays} days."
        ));
        IRuleBuilderOptions<TelescopeUtilizationQuery, string> grouping = RuleFor(q => q.GroupBy).Must(
            g => EnumNames.Parse<UtilizationGrouping>(g) is not null
        );
        grouping.WithErrorCode(ReportCodes.GroupingInvalid);
        grouping.WithMessage("Reports are grouped by telescope, site or week.");
    }
}