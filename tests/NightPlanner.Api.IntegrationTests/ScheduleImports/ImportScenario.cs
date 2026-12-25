using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.ScheduleImports;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.ScheduleImports;

internal sealed record ImportScenario(PlanScenario Plan, IReadOnlyList<int> BlockIds)
{
    #region Static
    public const string Path = "/api/schedule-imports";

    public static readonly DateTimeOffset Dusk = new(2020, 3, 14, 22, 0, 0, TimeSpan.Zero);

    public static async Task<ImportScenario> CreateAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        PlanScenario plan = await PlanScenario.CreateAsync(factory, cancellationToken, Dusk);
        ObservationBlock[] blocks = Enumerable.Range(0, 5).Select(_ => plan.Block()).ToArray();
        await PlanScenario.StoreAsync(factory, cancellationToken, blocks);
        return new ImportScenario(plan, blocks.Select(b => b.Id).ToList());
    }
    public static StringContent Content(string body)
    {
        return new StringContent(body, Encoding.UTF8, "application/json");
    }
    public static async Task<JobResponse> SubmitAsync(HttpClient client, string body, string policy, CancellationToken cancellationToken)
    {
        using StringContent content = Content(body);
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri($"{Path}?policy={policy}", UriKind.Relative),
            content: content,
            cancellationToken: cancellationToken
        );
        response.EnsureSuccessStatusCode();
        JobResponse? job = await response.Content.ReadFromJsonAsync<JobResponse>(cancellationToken);
        return job!;
    }
    public static ScheduleImportResult ResultOf(JobResponse job)
    {
        return job.Result!.Value.Deserialize<ScheduleImportResult>(JsonSerializerOptions.Web)!;
    }
    public static async Task<List<int>> ArchivedBlocksAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ArchivedAssignments.OrderBy(a => a.Start).Select(a => a.ObservationBlockId).ToListAsync(cancellationToken);
    }
    public static async Task<ApiFactory> StartApiAsync(PostgresContainer postgres, string? database = null)
    {
        //A database of its own: the queue and the archive are shared by everything that uses the same database.
        ApiFactory factory = new()
        {
            Postgres = postgres,
            Database = database ?? JobRequests.NewDatabase(),
        };
        await factory.InitializeAsync();
        return factory;
    }
    #endregion

    #region Instance
    public ImportedRecord Record(int block, int start, int end)
    {
        return new ImportedRecord(BlockIds[block], Plan.TelescopeId, Plan.InstrumentId, Dusk.AddMinutes(start), Dusk.AddMinutes(end));
    }
    public ImportedRecord[] SpecificationExample()
    {
        //R1 22:00-01:00, R2 22:30-23:00, R3 23:00-23:30, R4 23:15-00:00, R5 00:00-00:30.
        return [Record(0, 0, 180), Record(1, 30, 60), Record(2, 60, 90), Record(3, 75, 120), Record(4, 120, 150)];
    }
    public string Json()
    {
        return JsonSerializer.Serialize(SpecificationExample(), JsonSerializerOptions.Web);
    }
    #endregion
}