namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Settings of imports.</summary>
internal sealed class ImportOptions
{
    #region Static
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Imports";
    #endregion

    #region Instance
    /// <summary>Directory for the uploaded files.</summary>
    public string Directory { get; init; } = Path.Combine(Path.GetTempPath(), "nightplanner-imports");
    #endregion
}