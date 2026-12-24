using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Audit;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.ObservationBlocks;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.IntegrationTests.Audit;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class AuditTests(ApiFactory thisFactory)
{
    #region Static
    private static async Task<PageResponse<AuditEntryResponse>> ReadAsync(HttpClient client, string query, CancellationToken cancellationToken)
    {
        Uri uri = new($"/api/audit?{query}", UriKind.Relative);
        PageResponse<AuditEntryResponse>? page = await client.GetFromJsonAsync<PageResponse<AuditEntryResponse>>(uri, cancellationToken);
        return page!;
    }
    private static string Describe(IEnumerable<AuditEntryResponse> entries)
    {
        return string.Join(' ', entries.Select(e => FormattableString.Invariant($"{e.Action}:{e.ObId}<{e.CauseObId}")));
    }
    #endregion

    #region Instance
    private HttpClient ClientFor(ProgramScenario scenario)
    {
        return thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
    }

    [Test]
    public async Task Audit_ShowsEveryOperationOnBlocks(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient owner = ClientFor(scenario);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        string[] operations =
        [
            nameof(AuditAction.Cancellation),
            nameof(AuditAction.DependencyChange),
            nameof(AuditAction.Submission),
            nameof(AuditAction.Submission),
            nameof(AuditAction.Withdrawal),
        ];

        //Act
        List<int> ids = await owner.SubmitForIdsAsync(scenario.ProgramId, [scenario.Block(), scenario.Block()], cancellationToken);
        using HttpResponseMessage changed = await owner.ChangeDependenciesAsync(ids[1], [ids[0]], cancellationToken, lagMinutes: 15);
        using HttpResponseMessage withdrawn = await owner.WithdrawAsync(ids[0], cancellationToken);
        PageResponse<AuditEntryResponse> log = await ReadAsync(planner, $"programId={scenario.ProgramId}", cancellationToken);
        PageResponse<AuditEntryResponse> second = await ReadAsync(planner, $"userId={scenario.Owner}&page=2&pageSize=2", cancellationToken);
        DependencyChange? dependencies = log.Items.Single(e => e.Action == nameof(AuditAction.DependencyChange)).Dependencies;

        //Assert
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(withdrawn.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(log.Items.All(e => e.UserId == scenario.Owner && e.ProgramId == scenario.ProgramId)).IsTrue();
        await Assert.That(log.Items.Select(e => e.Action).Order().SequenceEqual(operations)).IsTrue();
        await Assert.That(Describe(log.Items.Where(e => e.CauseObId is not null))).IsEqualTo($"Cancellation:{ids[1]}<{ids[0]}");
        await Assert.That(dependencies!.Before).IsEmpty();
        await Assert.That(dependencies.After.Single().PredecessorId).IsEqualTo(ids[0]);
        await Assert.That(dependencies.After.Single().LagMinutes).IsEqualTo(15);
        await Assert.That((second.Total, second.Items.Count)).IsEqualTo((5, 2));
        await Assert.That(second.Items.Select(e => e.Id).SequenceEqual(log.Items.Skip(2).Take(2).Select(e => e.Id))).IsTrue();
    }

    [Test]
    public async Task Audit_FiltersByHalfOpenPeriod(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        DateTimeOffset noon = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuditEntries.AddRange(Enumerable.Range(0, 3).Select(
            h => new AuditEntry("user", AuditAction.Submission, scenario.ProgramId, block, noon.AddHours(h))
        ));
        await db.SaveChangesAsync(cancellationToken);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        string program = $"programId={scenario.ProgramId}";

        //Act: 14:00+02:00 is 12:00 UTC.
        PageResponse<AuditEntryResponse> between = await ReadAsync(
            client: planner,
            query: $"{program}&from=2026-03-01T14:00:00%2B02:00&to=2026-03-01T14:00:00Z",
            cancellationToken: cancellationToken
        );
        PageResponse<AuditEntryResponse> since = await ReadAsync(planner, $"{program}&from=2026-03-01T14:00:00Z", cancellationToken);
        PageResponse<AuditEntryResponse> ofOther = await ReadAsync(planner, $"{program}&userId=nobody", cancellationToken);

        //Assert
        await Assert.That(between.Items.Select(e => e.OccurredAt).SequenceEqual([noon.AddHours(1), noon])).IsTrue();
        await Assert.That(since.Items.Single().OccurredAt).IsEqualTo(noon.AddHours(2));
        await Assert.That(ofOther.Total).IsEqualTo(0);
    }

    [Test]
    public async Task Audit_HasNoEntry_WhenOperationIsRejected(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int withdrawn = await scenario.StoreBlockAsync(thisFactory, withdrawn: true, cancellationToken);
        using HttpClient owner = ClientFor(scenario);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        NewObservationBlock invalid = scenario.Block() with
        {
            TargetId = int.MaxValue,
        };

        //Act
        using HttpResponseMessage batch = await owner.SubmitAsync(scenario.ProgramId, [scenario.Block(), invalid], cancellationToken);
        using HttpResponseMessage repeated = await owner.WithdrawAsync(withdrawn, cancellationToken);
        PageResponse<AuditEntryResponse> log = await ReadAsync(planner, $"programId={scenario.ProgramId}", cancellationToken);

        //Assert
        await Assert.That(batch.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(log.Total).IsEqualTo(0);
    }

    [Test]
    public async Task Audit_RejectsOtherRolesAndInvalidPeriod(CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient analyst = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);
        Uri all = new("/api/audit", UriKind.Relative);
        Uri empty = new("/api/audit?from=2026-03-01T12:00:00Z&to=2026-03-01T12:00:00Z", UriKind.Relative);

        //Act
        using HttpResponseMessage forbidden = await analyst.GetAsync(all, cancellationToken);
        using HttpResponseMessage invalid = await planner.GetAsync(empty, cancellationToken);
        string? code = await invalid.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(code).IsEqualTo(AuditCodes.PeriodInvalid);
    }
    #endregion
}