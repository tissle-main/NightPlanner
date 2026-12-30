using NightPlanner.Api.Persistence;
using NightPlanner.DataGen;

namespace NightPlanner.Api.Seeding;

/// <summary>Command that fills the database with test data.</summary>
internal sealed partial class SeedCommand
{
    #region Static
    /// <summary>Name of the command in the command line.</summary>
    public const string Name = "seed";

    /// <summary>Logs the help after wrong arguments.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="usage">Help on the arguments.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "Invalid arguments. Usage: {Usage}")]
    private static partial void LogUsage(ILogger logger, string usage);

    /// <summary>Logs that the existing data was kept.</summary>
    /// <param name="logger">Logger to write to.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "The database already has data; add --reset to replace it")]
    private static partial void LogNotEmpty(ILogger logger);

    /// <summary>Logs the amount of generated data.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="scale">Scale of the data.</param>
    /// <param name="seed">Number that determines the generated values.</param>
    /// <param name="date">First night of the data.</param>
    /// <param name="blocks">Number of observation blocks.</param>
    /// <param name="plans">Number of plans.</param>
    /// <param name="windows">Number of visibility windows.</param>
    /// <param name="elapsedSeconds">Time taken, in seconds.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Seeded {Scale} data with seed {Seed} for {Date:yyyy-MM-dd}: {Blocks} observation blocks, "
            + "{Plans} plans, {Windows} visibility windows in {ElapsedSeconds:F1} s"
    )]
    private static partial void LogSeeded(
        ILogger logger,
        DataScale scale,
        ulong seed,
        DateOnly date,
        int blocks,
        int plans,
        int windows,
        double elapsedSeconds
    );

    /// <summary>Runs the command and returns the exit code of the process.</summary>
    /// <param name="services">Services of the application.</param>
    /// <param name="args">Arguments from the command line.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Exit code of the process; zero after a success.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        ILogger<SeedCommand> logger = services.GetRequiredService<ILogger<SeedCommand>>();
        SeedArguments? arguments = SeedArguments.Parse(args);
        if(arguments is null)
        {
            LogUsage(logger, SeedArguments.Usage);
            return 1;
        }
        TimeProvider timeProvider = services.GetRequiredService<TimeProvider>();
        long started = timeProvider.GetTimestamp();

        await services.MigrateDatabaseAsync(cancellationToken);
        DataSet data = DataGenerator.Generate(arguments.Options);
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        DataSetWriter writer = new(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        if(!await writer.WriteAsync(data, arguments.Reset, cancellationToken))
        {
            LogNotEmpty(logger);
            return 1;
        }
        double elapsedSeconds = timeProvider.GetElapsedTime(started).TotalSeconds;
        LogSeeded(
            logger: logger,
            scale: arguments.Options.Scale,
            seed: arguments.Options.Seed,
            date: arguments.Options.Date,
            blocks: data.ObservationBlocks.Count,
            plans: data.Plans.Count,
            windows: data.VisibilityWindows.Count,
            elapsedSeconds: elapsedSeconds
        );
        return 0;
    }
    #endregion
}