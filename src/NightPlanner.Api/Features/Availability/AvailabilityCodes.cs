namespace NightPlanner.Api.Features.Availability;

/// <summary>Error codes of the search for free time.</summary>
internal static class AvailabilityCodes
{
    /// <summary>The number of results is out of range.</summary>
    public const string LimitInvalid = "availability_limit_invalid";

    /// <summary>The duration is out of range.</summary>
    public const string DurationInvalid = "availability_duration_invalid";
}