namespace NightPlanner.Api.Features.Plans;

internal static class PlanCodes
{
    public const string NotFound = "plan_not_found";
    public const string VersionNotFound = "plan_version_not_found";
    public const string NightNotFound = "night_not_found";
    public const string NightAlreadyPublished = "night_already_published";
    public const string NoOpenNights = "no_open_nights";
    public const string NotPublished = "plan_not_published";
    public const string ChangesSizeInvalid = "plan_changes_size_invalid";
    public const string ChangesObDuplicate = "plan_changes_ob_duplicate";
    public const string StartInvalid = "plan_start_invalid";
    public const string StrategyUnknown = "strategy_unknown";
}