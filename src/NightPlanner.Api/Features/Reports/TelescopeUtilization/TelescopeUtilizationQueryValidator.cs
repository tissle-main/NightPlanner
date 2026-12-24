using FluentValidation;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

internal sealed class TelescopeUtilizationQueryValidator : AbstractValidator<TelescopeUtilizationQuery>
{
    #region Static
    private static bool IsPeriodValid(TelescopeUtilizationQuery query)
    {
        return query.From is not DateOnly from
            || query.To is not DateOnly to
            || to.DayNumber - from.DayNumber is >= 1 and <= TelescopeUtilizationQuery.MaxPeriodDays;
    }
    #endregion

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