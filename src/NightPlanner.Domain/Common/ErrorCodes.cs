namespace NightPlanner.Domain.Common;

/// <summary>Machine-readable codes of domain errors.</summary>
/// <remarks>The codes are part of the public API contract, so existing values must not change.</remarks>
public static class ErrorCodes
{
    /// <summary>The dependencies of the blocks form a cycle.</summary>
    public const string DependencyCycle = "dependency_cycle";

    /// <summary>The same predecessor is listed more than once.</summary>
    public const string DependencyDuplicate = "dependency_duplicate";

    /// <summary>The lag after the predecessor is negative.</summary>
    public const string DependencyLagInvalid = "dependency_lag_invalid";

    /// <summary>The predecessor belongs to another program.</summary>
    public const string DependencyOtherProgram = "dependency_other_program";

    /// <summary>The predecessor will never be completed.</summary>
    public const string DependencyPredecessorUnavailable = "dependency_predecessor_unavailable";

    /// <summary>A block depends on itself.</summary>
    public const string DependencySelf = "dependency_self";

    /// <summary>The forecast cloud cover is not a percentage.</summary>
    public const string ForecastCloudCoverInvalid = "forecast_cloud_cover_invalid";

    /// <summary>A forecast is replaced by one for another site or hour.</summary>
    public const string ForecastHourMismatch = "forecast_hour_mismatch";

    /// <summary>A forecast interval does not start at a whole hour.</summary>
    public const string ForecastHourNotAligned = "forecast_hour_not_aligned";

    /// <summary>The forecast humidity is not a percentage.</summary>
    public const string ForecastHumidityInvalid = "forecast_humidity_invalid";

    /// <summary>The forecast seeing is not positive.</summary>
    public const string ForecastSeeingInvalid = "forecast_seeing_invalid";

    /// <summary>The forecast wind speed is negative.</summary>
    public const string ForecastWindSpeedInvalid = "forecast_wind_speed_invalid";

    /// <summary>The instrument is already allowed on the telescope.</summary>
    public const string InstrumentAlreadyCompatible = "instrument_already_compatible";

    /// <summary>The instrument is already installed for the night.</summary>
    public const string InstrumentAlreadyInstalled = "instrument_already_installed";

    /// <summary>A capability of an instrument has a wrong format.</summary>
    public const string InstrumentCapabilityInvalid = "instrument_capability_invalid";

    /// <summary>The instrument cannot be installed on the telescope.</summary>
    public const string InstrumentIncompatible = "instrument_incompatible";

    /// <summary>The instrument name is empty or too long.</summary>
    public const string InstrumentNameInvalid = "instrument_name_invalid";

    /// <summary>The instrument and the telescope belong to different sites.</summary>
    public const string InstrumentOtherSite = "instrument_other_site";

    /// <summary>The end of an interval is not after its start.</summary>
    public const string IntervalEmpty = "interval_empty";

    /// <summary>The maintenance window has already ended.</summary>
    public const string MaintenanceInPast = "maintenance_in_past";

    /// <summary>The telescope is observing during the new maintenance window.</summary>
    public const string MaintenanceObservationRunning = "maintenance_observation_running";

    /// <summary>The maintenance window is longer than allowed.</summary>
    public const string MaintenanceTooLong = "maintenance_too_long";

    /// <summary>The declination of the Moon is out of range.</summary>
    public const string MoonDeclinationInvalid = "moon_declination_invalid";

    /// <summary>Moon data is replaced by data for another site or hour.</summary>
    public const string MoonHourMismatch = "moon_hour_mismatch";

    /// <summary>Moon data does not start at a whole hour.</summary>
    public const string MoonHourNotAligned = "moon_hour_not_aligned";

    /// <summary>The illumination of the Moon is not a percentage.</summary>
    public const string MoonIlluminationInvalid = "moon_illumination_invalid";

    /// <summary>The right ascension of the Moon is out of range.</summary>
    public const string MoonRightAscensionInvalid = "moon_right_ascension_invalid";

    /// <summary>The night has already ended.</summary>
    public const string NightEnded = "night_ended";

    /// <summary>The night has not started yet.</summary>
    public const string NightNotStarted = "night_not_started";

    /// <summary>A required capability has a wrong format.</summary>
    public const string ObCapabilityInvalid = "ob_capability_invalid";

    /// <summary>The completion time of a block is before its start.</summary>
    public const string ObCompletedBeforeStart = "ob_completed_before_start";

    /// <summary>The duration of a block is out of range.</summary>
    public const string ObDurationInvalid = "ob_duration_invalid";

    /// <summary>The status of the block does not allow the action.</summary>
    public const string ObInvalidTransition = "ob_invalid_transition";

    /// <summary>The nights of a series instance have not passed yet, so it cannot be missed.</summary>
    public const string ObIntervalNotPassed = "ob_interval_not_passed";

    /// <summary>The cloud cover limit is not a percentage.</summary>
    public const string ObMaxCloudCoverInvalid = "ob_max_cloud_cover_invalid";

    /// <summary>The Moon illumination limit is not a percentage.</summary>
    public const string ObMaxMoonIlluminationInvalid = "ob_max_moon_illumination_invalid";

    /// <summary>The seeing limit is not positive.</summary>
    public const string ObMaxSeeingInvalid = "ob_max_seeing_invalid";

    /// <summary>The minimum distance to the Moon is out of range.</summary>
    public const string ObMinMoonDistanceInvalid = "ob_min_moon_distance_invalid";

    /// <summary>No instrument has all the required capabilities.</summary>
    public const string ObNoCapableInstrument = "ob_no_capable_instrument";

    /// <summary>The block is not an instance of a series.</summary>
    public const string ObNotInSeries = "ob_not_in_series";

    /// <summary>A predecessor is not completed, or its lag has not passed.</summary>
    public const string ObPredecessorIncomplete = "ob_predecessor_incomplete";

    /// <summary>The block belongs to another program.</summary>
    public const string ObProgramMismatch = "ob_program_mismatch";

    /// <summary>The reason does not fit a return to the queue.</summary>
    public const string ObReturnReasonInvalid = "ob_return_reason_invalid";

    /// <summary>Only one bound of the start window is set, or a required window is missing.</summary>
    public const string ObStartWindowIncomplete = "ob_start_window_incomplete";

    /// <summary>The earliest start is after the latest one.</summary>
    public const string ObStartWindowInvalid = "ob_start_window_invalid";

    /// <summary>The block is not assigned in the plan.</summary>
    public const string PlanAssignmentNotFound = "plan_assignment_not_found";

    /// <summary>The plan is closed and cannot change.</summary>
    public const string PlanClosed = "plan_closed";

    /// <summary>The status of the plan does not allow the action.</summary>
    public const string PlanInvalidTransition = "plan_invalid_transition";

    /// <summary>The block is already assigned in the plan.</summary>
    public const string PlanObAlreadyAssigned = "plan_ob_already_assigned";

    /// <summary>The strategy name of a plan is empty or too long.</summary>
    public const string PlanStrategyInvalid = "plan_strategy_invalid";

    /// <summary>The allocated time of a program is negative.</summary>
    public const string ProgramAllocationInvalid = "program_allocation_invalid";

    /// <summary>The program category is unknown.</summary>
    public const string ProgramCategoryInvalid = "program_category_invalid";

    /// <summary>The program name is empty or too long.</summary>
    public const string ProgramNameInvalid = "program_name_invalid";

    /// <summary>The identifier of the principal investigator is empty or too long.</summary>
    public const string ProgramPiInvalid = "program_pi_invalid";

    /// <summary>The program does not have enough remaining time.</summary>
    public const string QuotaExceeded = "quota_exceeded";

    /// <summary>The number of quota minutes is not positive.</summary>
    public const string QuotaMinutesInvalid = "quota_minutes_invalid";

    /// <summary>More minutes are released or used than are reserved.</summary>
    public const string QuotaNotReserved = "quota_not_reserved";

    /// <summary>The nights of a series go beyond the calendar.</summary>
    public const string SeriesAnchorInvalid = "series_anchor_invalid";

    /// <summary>A series would start before the next night.</summary>
    public const string SeriesAnchorTooEarly = "series_anchor_too_early";

    /// <summary>The number of instances of a series is out of range.</summary>
    public const string SeriesInstancesInvalid = "series_instances_invalid";

    /// <summary>The period of a series is out of range.</summary>
    public const string SeriesPeriodInvalid = "series_period_invalid";

    /// <summary>The tolerance of a series is negative or too large for its period.</summary>
    public const string SeriesToleranceInvalid = "series_tolerance_invalid";

    /// <summary>The site name is empty or too long.</summary>
    public const string SiteNameInvalid = "site_name_invalid";

    /// <summary>The time zone of a site is unknown.</summary>
    public const string SiteTimeZoneUnknown = "site_time_zone_unknown";

    /// <summary>The declination of a target is out of range.</summary>
    public const string TargetDeclinationInvalid = "target_declination_invalid";

    /// <summary>The target name is empty or too long.</summary>
    public const string TargetNameInvalid = "target_name_invalid";

    /// <summary>The right ascension of a target is out of range.</summary>
    public const string TargetRightAscensionInvalid = "target_right_ascension_invalid";

    /// <summary>The change-over time is negative.</summary>
    public const string TelescopeChangeOverInvalid = "telescope_change_over_invalid";

    /// <summary>The telescope is under maintenance.</summary>
    public const string TelescopeInMaintenance = "telescope_in_maintenance";

    /// <summary>The telescope name is empty or too long.</summary>
    public const string TelescopeNameInvalid = "telescope_name_invalid";

    /// <summary>The telescope is still observing another block.</summary>
    public const string TelescopeBusy = "telescope_busy";

    /// <summary>The telescope belongs to another site.</summary>
    public const string TelescopeOtherSite = "telescope_other_site";

    /// <summary>The telescope has no free port.</summary>
    public const string TelescopePortsExhausted = "telescope_ports_exhausted";

    /// <summary>The number of ports is out of range.</summary>
    public const string TelescopePortsInvalid = "telescope_ports_invalid";

    /// <summary>The settle time is negative.</summary>
    public const string TelescopeSettleInvalid = "telescope_settle_invalid";

    /// <summary>The slew rate is not positive.</summary>
    public const string TelescopeSlewRateInvalid = "telescope_slew_rate_invalid";

    /// <summary>The time is not in UTC.</summary>
    public const string TimeNotUtc = "time_not_utc";

    /// <summary>The time is not a whole minute.</summary>
    public const string TimeNotWholeMinute = "time_not_whole_minute";

    /// <summary>A target of opportunity cannot be moved or removed from the plan.</summary>
    public const string TooFixed = "too_fixed";

    /// <summary>The window of a target of opportunity is shorter than the observation.</summary>
    public const string TooWindowTooShort = "too_window_too_short";
}