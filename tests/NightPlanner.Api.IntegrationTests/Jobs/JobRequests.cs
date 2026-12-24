using System.Globalization;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.IntegrationTests.Jobs;

internal static class JobRequests
{
    private static Uri UriOf(Guid id)
    {
        return new Uri($"/api/jobs/{id}", UriKind.Relative);
    }
    public static string NewDatabase()
    {
        return $"jobs_{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}";
    }

    public static async Task<JobResponse> GetJobAsync(this HttpClient client, Guid id, CancellationToken cancellationToken)
    {
        JobResponse? job = await client.GetFromJsonAsync<JobResponse>(UriOf(id), cancellationToken);
        return job!;
    }
    public static Task<HttpResponseMessage> CancelJobAsync(this HttpClient client, Guid id, CancellationToken cancellationToken)
    {
        return client.DeleteAsync(UriOf(id), cancellationToken);
    }
    public static async Task EnqueueAsync(this ApiFactory factory, Guid id, string type, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        JobQueue queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        await queue.EnqueueAsync(id, type, partitionKey: "tests", payload: "{}", cancellationToken);
    }
    public static async Task ChangeJobAsync(this ApiFactory factory, Guid id, Action<BackgroundJob> change, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(await db.BackgroundJobs.SingleAsync(j => j.Id == id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }
}