using NightPlanner.Api.Persistence;
using NightPlanner.DataGen;

namespace NightPlanner.Api.Seeding;

internal sealed partial class SeedCommand
{
    #region Static
    public const string Name = "seed";

    [LoggerMessage(Level = LogLevel.Error, Message = "Invalid arguments. Usage: {Usage}")]
    private static partial void LogUsage(ILogger logger, string usage);

    [LoggerMessage(Level = LogLevel.Error, Message = "The database already has data; add --reset to replace it")]
    private static partial void LogNotEmpty(ILogger logger);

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