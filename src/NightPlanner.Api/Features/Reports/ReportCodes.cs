namespace NightPlanner.Api.Features.Reports;

/// <summary>Error codes of the reports.</summary>
internal static class ReportCodes
{
    /// <summary>The period is empty or too long.</summary>
    public const string PeriodInvalid = "report_period_invalid";

    /// <summary>The grouping is unknown.</summary>
    public const string GroupingInvalid = "report_grouping_invalid";

    /// <summary>The category in the filter is unknown.</summary>
    public const string CategoryFilterInvalid = "category_filter_invalid";
}