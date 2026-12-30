namespace NightPlanner.Api.Jobs;

/// <summary>Settings of background jobs.</summary>
internal sealed class JobOptions
{
    #region Static
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Jobs";

    /// <summary>Tells whether this instance runs background work.</summary>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns><c>true</c> if this instance runs background work; otherwise, <c>false</c>.</returns>
    public static bool AreEnabled(IConfiguration configuration)
    {
        JobOptions options = configuration.GetSection(SectionName).Get<JobOptions>() ?? new();
        return options.Enabled;
    }
    #endregion

    #region Instance
    /// <summary>Whether this instance runs background work.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Number of jobs that can run at the same time.</summary>
    public int Workers { get; init; } = 4;

    /// <summary>Time between two checks of an empty queue.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Delay before the second attempt; it doubles with every further one.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);
    #endregion
}