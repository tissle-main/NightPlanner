using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Fakes;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.IntegrationTests.WeatherUpdates;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.IntegrationTests.Jobs;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class JobCancellationTests(PostgresContainer thisPostgres)
{
    private async Task<ApiFactory> StartApiAsync()
    {
        //A database of its own: the queue is shared by everything that uses the same database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = JobRequests.NewDatabase(),
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Cancel_StopsQueuedJobAtOnce(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        using HttpClient planner = factory.CreateAuthenticatedClient();
        Guid id = Guid.NewGuid();
        await factory.EnqueueAsync(id, JobTypes.Forecast, cancellationToken);

        //Act
        using HttpResponseMessage cancelled = await planner.CancelJobAsync(id, cancellationToken);
        int runs = await factory.RunJobsAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(id, cancellationToken);
        using HttpResponseMessage repeated = await planner.CancelJobAsync(id, cancellationToken);
        string? repeatedCode = await repeated.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(cancelled.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(runs).IsEqualTo(0);
        await Assert.That((job.Status, job.StartedAt)).IsEqualTo((nameof(JobStatus.Cancelled), null));
        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(repeatedCode).IsEqualTo(JobCodes.AlreadyFinished);
    }

    [Test]
    [Arguments(CancelledJobHandler.StoppingType)]
    [Arguments(CancelledJobHandler.FailingType)]
    public async Task Cancel_StopsRunningJob_WithoutAnotherAttempt(string type, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        await using WebApplicationFactory<Program> extended = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddKeyedScoped<IJobHandler, CancelledJobHandler>(type);
            });
        });
        using HttpClient planner = factory.CreateAuthenticatedClient();
        Guid id = Guid.NewGuid();
        await factory.EnqueueAsync(id, type, cancellationToken);
        JobRunner runner = extended.Services.GetRequiredService<JobRunner>();

        //Act
        await runner.RunNextAsync(cancellationToken);
        bool ranAgain = await runner.RunNextAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(id, cancellationToken);

        //Assert
        await Assert.That(ranAgain).IsFalse();
        await Assert.That((job.Status, job.Error)).IsEqualTo((nameof(JobStatus.Cancelled), null));
        await Assert.That(job.Progress).IsEqualTo(type == CancelledJobHandler.StoppingType ? 0.5m : 0.25m);
    }

    [Test]
    public async Task Cancel_IsKept_WhenProcessStopsBeforeItIsNoticed(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        using HttpClient planner = factory.CreateAuthenticatedClient();
        Guid id = Guid.NewGuid();
        await factory.EnqueueAsync(id, JobTypes.Forecast, cancellationToken);
        await factory.ChangeJobAsync(id, j => j.Start(DateTimeOffset.UtcNow), cancellationToken);

        //Act
        using HttpResponseMessage requested = await planner.CancelJobAsync(id, cancellationToken);
        JobResponse running = await planner.GetJobAsync(id, cancellationToken);
        await factory.RunJobsAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(id, cancellationToken);

        //Assert
        await Assert.That(requested.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(running.Status).IsEqualTo(nameof(JobStatus.Running));
        await Assert.That(job.Status).IsEqualTo(nameof(JobStatus.Cancelled));
    }

    [Test]
    public async Task Cancel_IsRejected_ForWeatherUpdatesUnknownJobsAndOtherRoles(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient investigator = factory.CreateAuthenticatedClient(role: Roles.PrincipalInvestigator);
        Guid id = Guid.NewGuid();
        await factory.EnqueueAsync(id, JobTypes.WeatherUpdate, cancellationToken);

        //Act
        using HttpResponseMessage weather = await planner.CancelJobAsync(id, cancellationToken);
        string? weatherCode = await weather.ReadCodeAsync(cancellationToken);
        using HttpResponseMessage unknown = await planner.CancelJobAsync(Guid.NewGuid(), cancellationToken);
        using HttpResponseMessage forbidden = await investigator.CancelJobAsync(id, cancellationToken);

        //Assert
        await Assert.That(weather.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(weatherCode).IsEqualTo(JobCodes.NotCancellable);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
}