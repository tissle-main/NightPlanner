namespace NightPlanner.Api.Features.Plans;

/// <summary>Error codes of the plan endpoints.</summary>
internal static class PlanCodes
{
    /// <summary>The plan does not exist.</summary>
    public const string NotFound = "plan_not_found";

    /// <summary>The version of the plan does not exist.</summary>
    public const string VersionNotFound = "plan_version_not_found";

    /// <summary>The night does not exist.</summary>
    public const string NightNotFound = "night_not_found";

    /// <summary>The night already has a published plan.</summary>
    public const string NightAlreadyPublished = "night_already_published";

    /// <summary>The night cannot be planned at any site.</summary>
    public const string NoOpenNights = "no_open_nights";

    /// <summary>The night has no published plan.</summary>
    public const string NotPublished = "plan_not_published";

    /// <summary>The number of changes is out of range.</summary>
    public const string ChangesSizeInvalid = "plan_changes_size_invalid";

    /// <summary>A block is named more than once.</summary>
    public const string ChangesObDuplicate = "plan_changes_ob_duplicate";

    /// <summary>The start is out of range.</summary>
    public const string StartInvalid = "plan_start_invalid";

    /// <summary>The planning strategy does not exist.</summary>
    public const string StrategyUnknown = "strategy_unknown";
}