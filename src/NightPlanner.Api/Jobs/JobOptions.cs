namespace NightPlanner.Api.Jobs;

internal sealed class JobOptions
{
    #region Static
    public const string SectionName = "Jobs";

    public static bool AreEnabled(IConfiguration configuration)
    {
        JobOptions options = configuration.GetSection(SectionName).Get<JobOptions>() ?? new();
        return options.Enabled;
    }
    #endregion

    #region Instance
    public bool Enabled { get; init; } = true;
    public int Workers { get; init; } = 4;
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);
    #endregion
}