using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.Reports.TelescopeUtilization;
using NightPlanner.Api.Features.ScheduleImports;
using NightPlanner.Api.Features.ScheduleImports.Run;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Fakes;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.IntegrationTests.WeatherUpdates;
using NightPlanner.Api.Jobs;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.IntegrationTests.ScheduleImports;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class ScheduleImportTests(PostgresContainer thisPostgres)
{
    #region Static
    private const int WritePercent = 61;

    private static string ToNdjson(IEnumerable<ImportedRecord> records)
    {
        return string.Join('\n', records.Select(r => JsonSerializer.Serialize(r, JsonSerializerOptions.Web)));
    }
    private static async Task<JobResponse> ImportAsync(ApiFactory factory, string body, string policy, CancellationToken cancellationToken)
    {
        using HttpClient planner = factory.CreateAuthenticatedClient();
        JobResponse accepted = await ImportScenario.SubmitAsync(planner, body, policy, cancellationToken);
        await factory.RunJobsAsync(cancellationToken);
        return await planner.GetJobAsync(accepted.JobId, cancellationToken);
    }
    private static int CountFiles(ApiFactory factory)
    {
        return Directory.GetFiles(factory.ImportsDirectory).Length;
    }
    #endregion

    #region Instance
    [Test]
    [Arguments(ImportPolicies.RejectAll, true, "")]
    [Arguments(ImportPolicies.SkipConflicting, false, "")]
    [Arguments(ImportPolicies.MaximizeKept, false, "1 2 4")]
    public async Task Import_FollowsPolicy_AndRepeatedFileAddsNothing(
        string policy,
        bool isRejected,
        string expected,
        CancellationToken cancellationToken
    )
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        ImportScenario scenario = await ImportScenario.CreateAsync(factory, cancellationToken);

        //Act
        JobResponse first = await ImportAsync(factory, scenario.Json(), policy, cancellationToken);
        List<int> archived = await ImportScenario.ArchivedBlocksAsync(factory, cancellationToken);
        JobResponse second = await ImportAsync(factory, ToNdjson(scenario.SpecificationExample()), policy, cancellationToken);
        List<int> archivedAgain = await ImportScenario.ArchivedBlocksAsync(factory, cancellationToken);
        ScheduleImportResult result = ImportScenario.ResultOf(first);
        ScheduleImportResult repeated = ImportScenario.ResultOf(second);
        int fileCount = CountFiles(factory);

        //Assert
        await Assert.That((first.Status, first.Progress)).IsEqualTo((nameof(JobStatus.Completed), 1m));
        await Assert.That(string.Join(' ', archived.Select(id => scenario.BlockIds.ToList().IndexOf(id)))).IsEqualTo(expected);
        await Assert.That((result.IsRejected, result.SavedCount)).IsEqualTo((isRejected, archived.Count));
        await Assert.That((result.Report.RecordCount, result.Report.TelescopeOverlaps.Total)).IsEqualTo((5, 5L));
        await Assert.That((repeated.SavedCount, repeated.AlreadyArchivedCount)).IsEqualTo((0, archived.Count));
        await Assert.That(string.Join(' ', archivedAgain)).IsEqualTo(string.Join(' ', archived));
        await Assert.That(fileCount).IsEqualTo(0);
    }

    [Test]
    public async Task Import_ReportsConflictsWithArchive_AndArchivedMinutes(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        ImportScenario scenario = await ImportScenario.CreateAsync(factory, cancellationToken);
        string earlier = ToNdjson([scenario.Record(0, 0, 60)]);
        string later = ToNdjson(
            records:
            [
                scenario.Record(1, 30, 60),
                scenario.Record(2, 60, 90),
                scenario.Record(3, 100, 110) with { End = TimeProvider.System.GetUtcNow().AddYears(1) },
                scenario.Record(4, 500, 520),
            ]
        );
        using HttpClient analyst = factory.CreateAuthenticatedClient(role: Roles.Analyst);

        //Act
        await ImportAsync(factory, earlier, ImportPolicies.RejectAll, cancellationToken);
        ScheduleImportResult result = ImportScenario.ResultOf(await ImportAsync(factory, later, ImportPolicies.SkipConflicting, cancellationToken));
        TelescopeUtilizationResponse? report = await analyst.GetFromJsonAsync<TelescopeUtilizationResponse>(
            requestUri: new Uri("/api/reports/telescope-utilization?from=2020-03-14&to=2020-03-15", UriKind.Relative),
            cancellationToken: cancellationToken
        );

        //Assert: the last record is outside the night, so it is archived but not reported.
        await Assert.That((result.SavedCount, result.DiscardedCount)).IsEqualTo((2, 1));
        await Assert.That(result.ArchiveConflicts.Items.Single().Archived.ObId).IsEqualTo(scenario.BlockIds[0]);
        await Assert.That(result.Report.InvalidRecords.Items.Single().Errors).Contains(ImportErrorCodes.NotInPast);
        await Assert.That((report!.Items.Single().ArchivedMinutes, report.Items.Single().Utilization)).IsEqualTo((90, 0.375m));
    }

    [Test]
    public async Task Import_ShowsProgress_AndLeavesNothingAfterCancellation(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        ImportScenario scenario = await ImportScenario.CreateAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        JobResponse accepted = await ImportScenario.SubmitAsync(planner, scenario.Json(), ImportPolicies.MaximizeKept, cancellationToken);
        using ProgressGate gate = new(factory.Services.GetRequiredService<IMeterFactory>(), WritePercent);

        //Act: the records are copied, but not committed.
        Task<int> run = Task.Run(() => factory.RunJobsAsync(cancellationToken), cancellationToken);
        await gate.Reached.WaitAsync(cancellationToken);
        JobResponse running = await planner.GetJobAsync(accepted.JobId, cancellationToken);
        using HttpResponseMessage cancelled = await planner.CancelJobAsync(accepted.JobId, cancellationToken);
        gate.Release();
        await run;
        JobResponse job = await planner.GetJobAsync(accepted.JobId, cancellationToken);
        List<int> archived = await ImportScenario.ArchivedBlocksAsync(factory, cancellationToken);
        int fileCount = CountFiles(factory);

        //Assert
        await Assert.That(running.Status).IsEqualTo(nameof(JobStatus.Running));
        await Assert.That(running.Progress).IsGreaterThan(0.6m);
        await Assert.That(cancelled.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(job.Status).IsEqualTo(nameof(JobStatus.Cancelled));
        await Assert.That(archived).IsEmpty();
        await Assert.That(fileCount).IsEqualTo(0);
    }

    [Test]
    public async Task Import_FailsAfterRestart_AndCanBeSubmittedAgain(CancellationToken cancellationToken)
    {
        //Arrange: the first instance stops while it writes the records.
        string database = JobRequests.NewDatabase();
        ImportScenario scenario;
        JobResponse accepted;
        await using(ApiFactory first = await ImportScenario.StartApiAsync(thisPostgres, database))
        {
            scenario = await ImportScenario.CreateAsync(first, cancellationToken);
            using HttpClient client = first.CreateAuthenticatedClient();
            accepted = await ImportScenario.SubmitAsync(client, scenario.Json(), ImportPolicies.MaximizeKept, cancellationToken);
            using ProgressGate gate = new(first.Services.GetRequiredService<IMeterFactory>(), WritePercent);
            using CancellationTokenSource stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task<int> run = Task.Run(() => first.RunJobsAsync(stopping.Token), cancellationToken);
            await gate.Reached.WaitAsync(cancellationToken);
            await stopping.CancelAsync();
            gate.Release();
            await Assert.That(async () => await run).Throws<OperationCanceledException>();
        }
        await using ApiFactory second = await ImportScenario.StartApiAsync(thisPostgres, database);
        using HttpClient planner = second.CreateAuthenticatedClient();

        //Act
        await second.RunJobsAsync(cancellationToken);
        JobResponse interrupted = await planner.GetJobAsync(accepted.JobId, cancellationToken);
        List<int> afterRestart = await ImportScenario.ArchivedBlocksAsync(second, cancellationToken);
        JobResponse repeated = await ImportAsync(second, scenario.Json(), ImportPolicies.MaximizeKept, cancellationToken);

        //Assert
        await Assert.That((interrupted.Status, interrupted.Error?.Code)).IsEqualTo((nameof(JobStatus.Failed), JobCodes.Interrupted));
        await Assert.That(afterRestart).IsEmpty();
        await Assert.That(ImportScenario.ResultOf(repeated).SavedCount).IsEqualTo(3);
    }

    [Test]
    [Arguments("[{\"obId\": 1}, ")]
    [Arguments("[{\"obId\": \"one\"}]")]
    [Arguments("{\"obId\": 1}\n{\"obId\": ")]
    [Arguments("[] []")]
    [Arguments("text")]
    public async Task Import_Fails_WhenFileIsMalformed(string body, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);

        //Act
        JobResponse job = await ImportAsync(factory, body, ImportPolicies.SkipConflicting, cancellationToken);
        int fileCount = CountFiles(factory);

        //Assert
        await Assert.That((job.Status, job.Error?.Code)).IsEqualTo((nameof(JobStatus.Failed), ScheduleImportCodes.JsonInvalid));
        await Assert.That(fileCount).IsEqualTo(0);
    }

    [Test]
    public async Task Import_KeepsItsError_WhenFileCannotBeDeleted(CancellationToken cancellationToken)
    {
        //Arrange: on Windows a file that is open elsewhere cannot be deleted.
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        JobResponse accepted = await ImportScenario.SubmitAsync(planner, "text", ImportPolicies.RejectAll, cancellationToken);
        await using FileStream held = new(Directory.GetFiles(factory.ImportsDirectory).Single(), FileMode.Open, FileAccess.Read, FileShare.Read);

        //Act
        await factory.RunJobsAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(accepted.JobId, cancellationToken);
        JobResponse next = await ImportScenario.SubmitAsync(planner, "[]", ImportPolicies.RejectAll, cancellationToken);

        //Assert
        await Assert.That((job.Status, job.Error?.Code)).IsEqualTo((nameof(JobStatus.Failed), ScheduleImportCodes.JsonInvalid));
        await Assert.That(next.Status).IsEqualTo(nameof(JobStatus.Queued));
    }

    [Test]
    public async Task Import_ReadsEveryFormOfFile(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        (string Body, int Count)[] files =
        [
            ("", 0),
            (" \r\n", 0),
            ("[]", 0),
            ("\uFEFF[{}, null]", 2),
            ("\uFEFF{}\r\n{}\r\n\r\n{}\r\n", 3),
        ];
        List<int> counts = [];

        //Act
        foreach((string body, int _) in files)
        {
            JobResponse job = await ImportAsync(factory, body, ImportPolicies.RejectAll, cancellationToken);
            counts.Add(ImportScenario.ResultOf(job).Report.RecordCount);
        }

        //Assert
        await Assert.That(string.Join(' ', counts)).IsEqualTo(string.Join(' ', files.Select(f => f.Count)));
    }

    [Test]
    public async Task Import_Fails_WhenThereAreTooManyRecords(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        string body = string.Join('\n', Enumerable.Repeat("{}", ScheduleImportHandler.MaxRecords + 1));

        //Act
        JobResponse job = await ImportAsync(factory, body, ImportPolicies.RejectAll, cancellationToken);

        //Assert
        await Assert.That((job.Status, job.Error?.Code)).IsEqualTo((nameof(JobStatus.Failed), ScheduleImportCodes.SizeInvalid));
    }

    [Test]
    public async Task Submit_DeletesFileOfCancelledImport_AndMissingFileFails(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        using HttpClient planner = factory.CreateAuthenticatedClient();

        //Act
        JobResponse cancelled = await ImportScenario.SubmitAsync(planner, "[]", ImportPolicies.RejectAll, cancellationToken);
        using HttpResponseMessage response = await planner.CancelJobAsync(cancelled.JobId, cancellationToken);
        int filesBefore = CountFiles(factory);
        JobResponse next = await ImportScenario.SubmitAsync(planner, "[]", ImportPolicies.RejectAll, cancellationToken);
        int filesAfter = CountFiles(factory);
        Directory.Delete(factory.ImportsDirectory, recursive: true);
        await factory.RunJobsAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(next.JobId, cancellationToken);

        //Assert
        await Assert.That((filesBefore, filesAfter)).IsEqualTo((1, 1));
        await Assert.That(job.Error?.Code).IsEqualTo(ScheduleImportCodes.FileMissing);
    }

    [Test]
    [Arguments("?policy=keep-all", ScheduleImportCodes.PolicyUnknown)]
    [Arguments("?limit=0", ScheduleImportCodes.LimitInvalid)]
    public async Task Submit_RejectsInvalidParameters(string query, string expectedCode, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using StringContent content = ImportScenario.Content("[]");

        //Act
        using HttpResponseMessage response = await planner.PostAsync(
            requestUri: new Uri(ImportScenario.Path + query, UriKind.Relative),
            content: content,
            cancellationToken: cancellationToken
        );
        string? code = await response.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(code).IsEqualTo(expectedCode);
    }

    [Test]
    public async Task Submit_IsForbidden_ForOtherRoles(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await ImportScenario.StartApiAsync(thisPostgres);
        List<HttpStatusCode> statuses = [];

        //Act
        foreach(string role in new[] { Roles.Analyst, Roles.Operator, Roles.PrincipalInvestigator })
        {
            using HttpClient client = factory.CreateAuthenticatedClient(role: role);
            using StringContent content = ImportScenario.Content("[]");
            using HttpResponseMessage response = await client.PostAsync(new Uri(ImportScenario.Path, UriKind.Relative), content, cancellationToken);
            statuses.Add(response.StatusCode);
        }

        //Assert
        await Assert.That(statuses.All(s => s == HttpStatusCode.Forbidden)).IsTrue();
    }
    #endregion
}