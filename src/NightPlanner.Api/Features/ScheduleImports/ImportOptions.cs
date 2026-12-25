namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed class ImportOptions
{
    #region Static
    public const string SectionName = "Imports";
    #endregion

    #region Instance
    public string Directory { get; init; } = Path.Combine(Path.GetTempPath(), "nightplanner-imports");
    #endregion
}