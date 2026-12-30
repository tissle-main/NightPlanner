namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Codes of errors in single records.</summary>
public static class ImportErrorCodes
{
    /// <summary>A required field is missing.</summary>
    public const string FieldMissing = "record_field_missing";

    /// <summary>The block does not exist.</summary>
    public const string BlockUnknown = "ob_unknown";

    /// <summary>The telescope does not exist.</summary>
    public const string TelescopeUnknown = "telescope_unknown";

    /// <summary>The instrument does not exist.</summary>
    public const string InstrumentUnknown = "instrument_unknown";

    /// <summary>The observation has not ended yet.</summary>
    public const string NotInPast = "record_not_in_past";
}