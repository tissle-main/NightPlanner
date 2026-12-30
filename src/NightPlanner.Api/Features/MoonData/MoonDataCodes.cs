namespace NightPlanner.Api.Features.MoonData;

/// <summary>Error codes of Moon data.</summary>
internal static class MoonDataCodes
{
    /// <summary>The number of hours is out of range.</summary>
    public const string HoursSizeInvalid = "moon_data_hours_size_invalid";

    /// <summary>The same hour occurs more than once.</summary>
    public const string HourDuplicate = "moon_data_hour_duplicate";
}