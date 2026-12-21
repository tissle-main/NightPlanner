namespace NightPlanner.Domain.Common;

/// <summary>Machine-readable codes of domain rule violations, returned as the ProblemDetails code.</summary>
public static class ErrorCodes
{
    public const string DependencyDuplicate = "dependency_duplicate";
    public const string DependencyLagInvalid = "dependency_lag_invalid";
    public const string DependencySelf = "dependency_self";
    public const string ForecastCloudCoverInvalid = "forecast_cloud_cover_invalid";
    public const string ForecastHourMismatch = "forecast_hour_mismatch";
    public const string ForecastHourNotAligned = "forecast_hour_not_aligned";
    public const string ForecastHumidityInvalid = "forecast_humidity_invalid";
    public const string ForecastSeeingInvalid = "forecast_seeing_invalid";
    public const string ForecastWindSpeedInvalid = "forecast_wind_speed_invalid";
    public const string InstrumentAlreadyCompatible = "instrument_already_compatible";
    public const string InstrumentAlreadyInstalled = "instrument_already_installed";
    public const string InstrumentCapabilityInvalid = "instrument_capability_invalid";
    public const string InstrumentIncompatible = "instrument_incompatible";
    public const string InstrumentNameInvalid = "instrument_name_invalid";
    public const string InstrumentOtherSite = "instrument_other_site";
    public const string IntervalEmpty = "interval_empty";
    public const string ObCapabilityInvalid = "ob_capability_invalid";
    public const string ObCompletedBeforeStart = "ob_completed_before_start";
    public const string ObDurationInvalid = "ob_duration_invalid";
    public const string ObInvalidTransition = "ob_invalid_transition";
    public const string ObMaxCloudCoverInvalid = "ob_max_cloud_cover_invalid";
    public const string ObMaxSeeingInvalid = "ob_max_seeing_invalid";
    public const string ObProgramMismatch = "ob_program_mismatch";
    public const string ObReturnReasonInvalid = "ob_return_reason_invalid";
    public const string ObStartWindowIncomplete = "ob_start_window_incomplete";
    public const string ObStartWindowInvalid = "ob_start_window_invalid";
    public const string PlanAssignmentNotFound = "plan_assignment_not_found";
    public const string PlanClosed = "plan_closed";
    public const string PlanInvalidTransition = "plan_invalid_transition";
    public const string PlanObAlreadyAssigned = "plan_ob_already_assigned";
    public const string ProgramAllocationInvalid = "program_allocation_invalid";
    public const string ProgramCategoryInvalid = "program_category_invalid";
    public const string ProgramNameInvalid = "program_name_invalid";
    public const string ProgramPiInvalid = "program_pi_invalid";
    public const string QuotaExceeded = "quota_exceeded";
    public const string QuotaMinutesInvalid = "quota_minutes_invalid";
    public const string QuotaNotReserved = "quota_not_reserved";
    public const string SiteNameInvalid = "site_name_invalid";
    public const string SiteTimeZoneUnknown = "site_time_zone_unknown";
    public const string TargetDeclinationInvalid = "target_declination_invalid";
    public const string TargetNameInvalid = "target_name_invalid";
    public const string TargetRightAscensionInvalid = "target_right_ascension_invalid";
    public const string TelescopeChangeOverInvalid = "telescope_change_over_invalid";
    public const string TelescopeNameInvalid = "telescope_name_invalid";
    public const string TelescopeOtherSite = "telescope_other_site";
    public const string TelescopePortsExhausted = "telescope_ports_exhausted";
    public const string TelescopePortsInvalid = "telescope_ports_invalid";
    public const string TelescopeSettleInvalid = "telescope_settle_invalid";
    public const string TelescopeSlewRateInvalid = "telescope_slew_rate_invalid";
    public const string TimeNotUtc = "time_not_utc";
    public const string TimeNotWholeMinute = "time_not_whole_minute";
}