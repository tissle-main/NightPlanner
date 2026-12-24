using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Reports;
using NightPlanner.Api.Features.Reports.ProgramQuotas;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.IntegrationTests.Reports;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class ProgramQuotasTests(PostgresContainer thisPostgres)
{
    #region Static
    private static readonly DateTimeOffset Now = new(2026, 3, 14, 12, 0, 0, TimeSpan.Zero);

    private static ObservationBlock Block(int programId, int targetId, int durationMinutes)
    {
        return new ObservationBlock(
            programId: programId,
            targetId: targetId,
            durationMinutes: durationMinutes,
            requiredCapabilities: ["imaging"],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: Now
        );
    }
    private static async Task SeedAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Target target = new("Target", rightAscensionDeg: 10d, declinationDeg: 20d);
        ScienceProgram mixed = new("Mixed", ProgramCategory.A, "pi", allocatedMinutes: 600);
        ScienceProgram exhausted = new("Exhausted", ProgramCategory.B, "pi", allocatedMinutes: 60);
        ScienceProgram idle = new("Idle", ProgramCategory.C, "pi", allocatedMinutes: 100);
        ScienceProgram popular = new("Popular", ProgramCategory.A, "pi", allocatedMinutes: 100);
        db.AddRange(target, mixed, exhausted, idle, popular);
        await db.SaveChangesAsync(cancellationToken);

        ObservationBlock completed = Block(mixed.Id, target.Id, 60);
        completed.Schedule(mixed);
        completed.Start(Now);
        completed.Complete(mixed, Now.AddMinutes(60));
        ObservationBlock scheduled = Block(mixed.Id, target.Id, 120);
        scheduled.Schedule(mixed);
        ObservationBlock withdrawn = Block(mixed.Id, target.Id, 300);
        withdrawn.Withdraw(mixed);
        ObservationBlock filling = Block(exhausted.Id, target.Id, 60);
        filling.Schedule(exhausted);
        db.ObservationBlocks.AddRange(completed, scheduled, withdrawn, filling);
        db.ObservationBlocks.AddRange(Block(mixed.Id, target.Id, 90), Block(mixed.Id, target.Id, 15));
        db.ObservationBlocks.AddRange(Block(exhausted.Id, target.Id, 30), Block(popular.Id, target.Id, 200));
        db.ObservationBlocks.Add(ObservationBlock.CreateTargetOfOpportunity(
            targetId: target.Id,
            durationMinutes: 45,
            requiredCapabilities: [],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            windowStart: Now,
            deadline: Now.AddHours(2),
            submittedAt: Now
        ));
        await db.SaveChangesAsync(cancellationToken);
    }
    private static async Task<PageResponse<ProgramQuotaResponse>> ReadAsync(
        HttpClient client,
        string parameters,
        CancellationToken cancellationToken
    )
    {
        Uri path = new($"/api/reports/program-quotas?{parameters}", UriKind.Relative);
        PageResponse<ProgramQuotaResponse>? page = await client.GetFromJsonAsync<PageResponse<ProgramQuotaResponse>>(path, cancellationToken);
        return page!;
    }
    private static async Task<string> ReadNamesAsync(HttpClient client, string parameters, CancellationToken cancellationToken)
    {
        PageResponse<ProgramQuotaResponse> page = await ReadAsync(client, parameters, cancellationToken);
        return string.Join(",", page.Items.Select(q => q.Name));
    }
    private static string Describe(ProgramQuotaResponse quota)
    {
        string pressure = quota.Pressure?.ToString("0.####", CultureInfo.InvariantCulture) ?? "null";
        string minutes = string.Create(
            provider: CultureInfo.InvariantCulture,
            handler: $"{quota.AllocatedMinutes} {quota.UsedMinutes} {quota.ReservedMinutes} {quota.RemainingMinutes}"
        );
        return string.Create(CultureInfo.InvariantCulture, $"{quota.Name} {quota.Category} {minutes} {quota.PendingDemandMinutes} {pressure}");
    }
    private static async Task<string?> ReadCodeAsync(HttpClient client, string parameters, CancellationToken cancellationToken)
    {
        Uri path = new($"/api/reports/program-quotas?{parameters}", UriKind.Relative);
        using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return problem.GetProperty("code").GetString();
    }
    #endregion

    #region Instance
    private async Task<ApiFactory> CreateFactoryAsync(CancellationToken cancellationToken)
    {
        //The report covers all programs, so it needs a database without the programs of other tests.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = $"quotas_{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}",
        };
        await factory.InitializeAsync();
        await SeedAsync(factory, cancellationToken);
        return factory;
    }

    [Test]
    public async Task Get_ReportsQuotaAndPendingDemand(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync(cancellationToken);
        using HttpClient client = factory.CreateAuthenticatedClient(role: Roles.Analyst);

        //Act
        PageResponse<ProgramQuotaResponse> all = await ReadAsync(client, parameters: "", cancellationToken);
        PageResponse<ProgramQuotaResponse> second = await ReadAsync(client, "category=a&page=2&pageSize=1", cancellationToken);

        //Assert
        await Assert.That(string.Join("; ", all.Items.Select(Describe))).IsEqualTo(
            expected: "Exhausted B 60 0 60 0 30 null; Idle C 100 0 0 100 0 0; Mixed A 600 60 120 420 105 0.25; Popular A 100 0 0 100 200 2"
        );
        await Assert.That(all.Total).IsEqualTo(4);
        await Assert.That(second.Items.Single().Name).IsEqualTo("Popular");
        await Assert.That(second.Total).IsEqualTo(2);
    }

    [Test]
    public async Task Get_SortsByEveryField(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync(cancellationToken);
        using HttpClient client = factory.CreateAuthenticatedClient();
        Dictionary<string, string> expected = new()
        {
            ["programId"] = "Mixed,Exhausted,Idle,Popular",
            ["-programId"] = "Popular,Idle,Exhausted,Mixed",
            ["-name"] = "Popular,Mixed,Idle,Exhausted",
            ["category"] = "Mixed,Popular,Exhausted,Idle",
            ["allocatedMinutes"] = "Exhausted,Idle,Popular,Mixed",
            ["-usedMinutes"] = "Mixed,Exhausted,Idle,Popular",
            ["-reservedMinutes"] = "Mixed,Exhausted,Idle,Popular",
            ["remainingMinutes"] = "Exhausted,Idle,Popular,Mixed",
            ["-pendingDemandMinutes"] = "Popular,Mixed,Exhausted,Idle",
            ["pressure"] = "Idle,Mixed,Popular,Exhausted",
            ["-pressure"] = "Popular,Mixed,Idle,Exhausted",
        };

        //Act
        Dictionary<string, string> sorted = [];
        foreach(string sort in expected.Keys)
        {
            sorted[sort] = await ReadNamesAsync(client, $"sort={sort}", cancellationToken);
        }

        //Assert
        await Assert.That(sorted).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Get_RejectsInvalidParameters(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync(cancellationToken);
        using HttpClient client = factory.CreateAuthenticatedClient();

        //Act
        string? category = await ReadCodeAsync(client, "category=D", cancellationToken);
        string? sort = await ReadCodeAsync(client, "sort=owner", cancellationToken);
        string? page = await ReadCodeAsync(client, "page=0", cancellationToken);

        //Assert
        await Assert.That(category).IsEqualTo(ReportCodes.CategoryFilterInvalid);
        await Assert.That(sort).IsEqualTo(ObservationBlockCodes.SortInvalid);
        await Assert.That(page).IsEqualTo(PageRequest.InvalidCode);
    }
    #endregion
}