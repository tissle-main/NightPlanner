using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Api.Persistence.Configurations;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using Npgsql;

namespace NightPlanner.Api.IntegrationTests.Persistence;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class DomainModelPersistenceTests(ApiFactory thisFactory)
{
    #region Static
    private static readonly DateTimeOffset Dusk = new(2026, 3, 14, 23, 0, 0, TimeSpan.Zero);

    private static string UniqueName(string prefix)
    {
        return $"{prefix} {Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}";
    }
    private static async Task<PostgresException> CatchPostgresExceptionAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch(DbUpdateException exception) when(exception.InnerException is PostgresException postgresException)
        {
            return postgresException;
        }
        catch(PostgresException exception)
        {
            return exception;
        }
        throw new InvalidOperationException("The database accepted the change.");
    }
    #endregion

    #region Instance
    private async Task<SeededNight> SeedNightAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Site site = new(UniqueName("Site"), "UTC");
        db.Sites.Add(site);
        await db.SaveChangesAsync(cancellationToken);

        Telescope telescope = new(site.Id, "T1", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: 2);
        Target target = new(UniqueName("Target"), rightAscensionDeg: 10d, declinationDeg: 20d);
        ScienceProgram program = new(UniqueName("Program"), ProgramCategory.A, "pi-1", allocatedMinutes: 600);
        db.AddRange(telescope, target, program);
        await db.SaveChangesAsync(cancellationToken);

        Instrument instrument = new(site.Id, UniqueName("SPEC"), ["spectroscopy", "slit:1.0"]);
        instrument.AllowOn(telescope);
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync(cancellationToken);

        Night night = new(site, Dusk, Dusk.AddHours(8));
        night.Install(instrument, telescope);
        db.Nights.Add(night);
        await db.SaveChangesAsync(cancellationToken);

        ObservationBlock predecessor = new(
            programId: program.Id,
            targetId: target.Id,
            durationMinutes: 60,
            requiredCapabilities: ["spectroscopy"],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: Dusk.AddDays(-10)
        );
        db.ObservationBlocks.Add(predecessor);
        db.VisibilityWindows.Add(new VisibilityWindow(target.Id, night.Id, Dusk, Dusk.AddHours(5)));
        db.WeatherForecastHours.Add(new WeatherForecastHour(site.Id, Dusk, cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m));
        await db.SaveChangesAsync(cancellationToken);

        return new SeededNight(
            SiteId: site.Id,
            TelescopeId: telescope.Id,
            InstrumentId: instrument.Id,
            NightId: night.Id,
            TargetId: target.Id,
            ProgramId: program.Id,
            PredecessorId: predecessor.Id
        );
    }

    [Test]
    public async Task SaveChanges_PersistsDomainModel(CancellationToken cancellationToken)
    {
        //Arrange
        SeededNight seeded = await SeedNightAsync(cancellationToken);
        Guid planId;
        await using(AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == seeded.ProgramId, cancellationToken);
            ObservationBlock dependent = new(
                programId: seeded.ProgramId,
                targetId: seeded.TargetId,
                durationMinutes: 30,
                requiredCapabilities: ["spectroscopy", "slit:1.0"],
                maxCloudCover: 50m,
                maxSeeing: 1.5m,
                earliestStart: Dusk.AddHours(1),
                latestStart: Dusk.AddHours(2),
                submittedAt: Dusk.AddDays(-5)
            );
            ObservationBlock predecessor = await db.ObservationBlocks.SingleAsync(o => o.Id == seeded.PredecessorId, cancellationToken);
            dependent.ReplaceDependencies([new Predecessor(predecessor, LagMinutes: 15)]);
            db.ObservationBlocks.Add(dependent);
            await db.SaveChangesAsync(cancellationToken);

            NightPlan plan = new(seeded.NightId, Dusk.AddHours(-6));
            plan.Assign(dependent.Id, seeded.TelescopeId, seeded.InstrumentId, Dusk.AddHours(1), Dusk.AddHours(1).AddMinutes(30));
            plan.Publish(Dusk.AddHours(-5));
            dependent.Schedule(program);
            db.NightPlans.Add(plan);
            await db.SaveChangesAsync(cancellationToken);
            planId = plan.Id;
        }

        //Act
        await using AsyncServiceScope readScope = thisFactory.Services.CreateAsyncScope();
        AppDbContext readDb = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        NightPlan storedPlan = await readDb.NightPlans.AsNoTracking().SingleAsync(p => p.Id == planId, cancellationToken);
        Assignment storedAssignment = storedPlan.Assignments.Single();
        ObservationBlock storedBlock = await readDb.ObservationBlocks.AsNoTracking().SingleAsync(
            predicate: o => o.Id == storedAssignment.ObservationBlockId,
            cancellationToken: cancellationToken
        );
        ScienceProgram storedProgram = await readDb.Programs.AsNoTracking().SingleAsync(p => p.Id == seeded.ProgramId, cancellationToken);
        Night storedNight = await readDb.Nights.AsNoTracking().SingleAsync(n => n.Id == seeded.NightId, cancellationToken);
        Instrument storedInstrument = await readDb.Instruments.AsNoTracking().SingleAsync(i => i.Id == seeded.InstrumentId, cancellationToken);

        //Assert
        await Assert.That(storedPlan.Status).IsEqualTo(NightPlanStatus.Published);
        await Assert.That(storedAssignment.Interval).IsEqualTo(new TimeInterval(Dusk.AddHours(1), Dusk.AddHours(1).AddMinutes(30)));
        await Assert.That(storedBlock.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(storedBlock.IsTimeCritical).IsTrue();
        await Assert.That(string.Join(',', storedBlock.RequiredCapabilities)).IsEqualTo("slit:1.0,spectroscopy");
        await Assert.That(storedBlock.Dependencies.Single().PredecessorId).IsEqualTo(seeded.PredecessorId);
        await Assert.That(storedBlock.Dependencies.Single().LagMinutes).IsEqualTo(15);
        await Assert.That(storedProgram.ReservedMinutes).IsEqualTo(30);
        await Assert.That(storedNight.Date).IsEqualTo(DateOnly.FromDateTime(Dusk.UtcDateTime));
        await Assert.That(storedNight.SiteId).IsEqualTo(seeded.SiteId);
        await Assert.That(storedNight.Installations.Single().TelescopeId).IsEqualTo(seeded.TelescopeId);
        await Assert.That(storedInstrument.IsCompatibleWith(seeded.TelescopeId)).IsTrue();
    }

    [Test]
    public async Task SaveChanges_Throws_WhenSecondPlanIsPublishedForSameNight(CancellationToken cancellationToken)
    {
        //Arrange
        SeededNight seeded = await SeedNightAsync(cancellationToken);
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        NightPlan first = new(seeded.NightId, Dusk.AddHours(-6));
        first.Publish(Dusk.AddHours(-6));
        db.NightPlans.Add(first);
        await db.SaveChangesAsync(cancellationToken);
        NightPlan second = new(seeded.NightId, Dusk.AddHours(-5));
        second.Publish(Dusk.AddHours(-5));
        db.NightPlans.Add(second);

        //Act
        PostgresException exception = await CatchPostgresExceptionAsync(async Task() =>
        {
            await db.SaveChangesAsync(cancellationToken);
        });

        //Assert
        await Assert.That(exception.SqlState).IsEqualTo(PostgresErrorCodes.UniqueViolation);
        await Assert.That(exception.ConstraintName).IsEqualTo(NightPlanConfiguration.PublishedPlanIndex);
    }

    [Test]
    public async Task SaveChanges_AllowsSeveralDraftsForSameNight(CancellationToken cancellationToken)
    {
        //Arrange
        SeededNight seeded = await SeedNightAsync(cancellationToken);
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        NightPlan published = new(seeded.NightId, Dusk.AddHours(-6));
        published.Publish(Dusk.AddHours(-6));
        db.NightPlans.AddRange(published, new NightPlan(seeded.NightId, Dusk.AddHours(-5)), new NightPlan(seeded.NightId, Dusk.AddHours(-4)));

        //Act
        await db.SaveChangesAsync(cancellationToken);
        int plans = await db.NightPlans.CountAsync(p => p.NightId == seeded.NightId, cancellationToken);

        //Assert
        await Assert.That(plans).IsEqualTo(3);
    }

    [Test]
    public async Task Database_RejectsQuotaOverflow_WhenDomainModelIsBypassed(CancellationToken cancellationToken)
    {
        //Arrange
        SeededNight seeded = await SeedNightAsync(cancellationToken);
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        //Act
        PostgresException exception = await CatchPostgresExceptionAsync(async Task() =>
        {
            await db.Database.ExecuteSqlAsync(
                sql: $"UPDATE programs SET reserved_minutes = allocated_minutes + 1 WHERE id = {seeded.ProgramId}",
                cancellationToken: cancellationToken
            );
        });

        //Assert
        await Assert.That(exception.SqlState).IsEqualTo(PostgresErrorCodes.CheckViolation);
        await Assert.That(exception.ConstraintName).IsEqualTo(ScienceProgramConfiguration.QuotaConstraint);
    }
    #endregion
}