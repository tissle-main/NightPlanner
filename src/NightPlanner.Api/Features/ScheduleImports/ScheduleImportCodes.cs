namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Error codes of schedule imports.</summary>
internal static class ScheduleImportCodes
{
    /// <summary>The content is not valid JSON.</summary>
    public const string JsonInvalid = "import_json_invalid";

    /// <summary>The size of the lists in the report is out of range.</summary>
    public const string LimitInvalid = "import_limit_invalid";

    /// <summary>The body of the request could not be read.</summary>
    public const string BodyUnreadable = "import_body_unreadable";

    /// <summary>The body of the request is too large.</summary>
    public const string BodyTooLarge = "import_body_too_large";

    /// <summary>The number of records is out of range.</summary>
    public const string SizeInvalid = "import_size_invalid";

    /// <summary>The policy does not exist.</summary>
    public const string PolicyUnknown = "import_policy_unknown";

    /// <summary>The uploaded file is no longer available.</summary>
    public const string FileMissing = "import_file_missing";
}