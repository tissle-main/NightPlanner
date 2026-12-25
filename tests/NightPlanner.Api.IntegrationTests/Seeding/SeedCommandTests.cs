using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Api.Seeding;
using NightPlanner.DataGen;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using Npgsql;

namespace NightPlanner.Api.IntegrationTests.Seeding;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class SeedCommandTests(PostgresContainer thisPostgres)
{
    private ServiceProvider CreateServices()
    {
        NpgsqlConnectionStringBuilder connection = new(thisPostgres.ConnectionString)
        {
            Database = $"seed_{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}",
        };
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(connection.ConnectionString).UseSnakeCaseNamingConvention();
        });
        return services.BuildServiceProvider();
    }

    [Test]
    [Arguments(DataScale.Small)]
    [Arguments(DataScale.Medium)]
    public async Task Run_StoresGeneratedData(DataScale scale, CancellationToken cancellationToken)
    {
        //Arrange
        await using ServiceProvider services = CreateServices();
        DataSet expected = DataGenerator.Generate(new GenerationOptions(scale, GenerationOptions.DefaultSeed, GenerationOptions.DefaultDate));

        //Act
        int exitCode = await SeedCommand.RunAsync(services, ["--scale", scale.ToString()], cancellationToken);
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        int assignments = await db.NightPlans.SelectMany(p => p.Assignments).CountAsync(cancellationToken);
        int reservedMinutes = await db.Programs.SumAsync(p => p.ReservedMinutes, cancellationToken);

        //Assert
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(await db.ObservationBlocks.CountAsync(cancellationToken)).IsEqualTo(expected.ObservationBlocks.Count);
        await Assert.That(await db.NightPlans.CountAsync(cancellationToken)).IsEqualTo(expected.Plans.Count);
        await Assert.That(assignments).IsEqualTo(expected.Plans.Sum(p => p.Assignments.Count));
        await Assert.That(await db.VisibilityWindows.CountAsync(cancellationToken)).IsEqualTo(expected.VisibilityWindows.Count);
        await Assert.That(await db.WeatherForecastHours.CountAsync(cancellationToken)).IsEqualTo(expected.WeatherForecastHours.Count);
        await Assert.That(await db.MoonHours.CountAsync(cancellationToken)).IsEqualTo(expected.MoonHours.Count);
        await Assert.That(await db.MaintenanceWindows.CountAsync(cancellationToken)).IsEqualTo(expected.MaintenanceWindows.Count);
        await Assert.That(reservedMinutes).IsEqualTo(expected.Programs.Sum(p => p.ReservedMinutes));
    }

    [Test]
    public async Task Run_RefusesNonEmptyDatabase_UnlessReset(CancellationToken cancellationToken)
    {
        //Arrange
        await using ServiceProvider services = CreateServices();
        await SeedCommand.RunAsync(services, [], cancellationToken);

        //Act
        int repeated = await SeedCommand.RunAsync(services, [], cancellationToken);
        int reset = await SeedCommand.RunAsync(services, ["--seed", "7", "--reset"], cancellationToken);

        //Assert
        await Assert.That(repeated).IsEqualTo(1);
        await Assert.That(reset).IsEqualTo(0);
    }

    [Test]
    public async Task Run_LeavesSequencesAfterGeneratedIds(CancellationToken cancellationToken)
    {
        //Arrange
        await using ServiceProvider services = CreateServices();
        await SeedCommand.RunAsync(services, [], cancellationToken);
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        int lastSiteId = await db.Sites.MaxAsync(s => s.Id, cancellationToken);
        int lastProgramId = await db.Programs.MaxAsync(p => p.Id, cancellationToken);
        Site site = new("Added after seeding", "UTC");
        ScienceProgram program = new("Added after seeding", ProgramCategory.B, "pi-99", allocatedMinutes: 60);

        //Act
        db.AddRange(site, program);
        await db.SaveChangesAsync(cancellationToken);

        //Assert
        await Assert.That(site.Id).IsGreaterThan(lastSiteId);
        await Assert.That(program.Id).IsGreaterThan(lastProgramId);
    }

    [Test]
    [Arguments("--scale", "large")]
    [Arguments("--scale", "5")]
    [Arguments("--date", "14.03.2026")]
    [Arguments("--unknown", "1")]
    public async Task Parse_ReturnsNull_WhenArgumentIsInvalid(string name, string value)
    {
        //Act
        SeedArguments? arguments = SeedArguments.Parse([name, value]);

        //Assert
        await Assert.That(arguments).IsNull();
    }

    [Test]
    public async Task Parse_ReadsAllArguments()
    {
        //Arrange
        SeedArguments expected = new(new GenerationOptions(DataScale.Medium, Seed: 9, new DateOnly(2026, 3, 14)), Reset: true);

        //Act
        SeedArguments? arguments = SeedArguments.Parse(["--scale", "medium", "--seed", "9", "--date", "2026-03-14", "--reset"]);

        //Assert
        await Assert.That(arguments).IsEqualTo(expected);
    }
}