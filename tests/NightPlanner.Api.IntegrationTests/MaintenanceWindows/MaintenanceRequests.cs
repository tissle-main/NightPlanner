using System.Net.Http.Json;
using NightPlanner.Api.Features.MaintenanceWindows.Create;
using NightPlanner.Api.IntegrationTests.Plans;

namespace NightPlanner.Api.IntegrationTests.MaintenanceWindows;

internal static class MaintenanceRequests
{
    public static Uri PathOf(int telescopeId)
    {
        return new Uri(FormattableString.Invariant($"/api/telescopes/{telescopeId}/maintenance-windows"), UriKind.Relative);
    }

    public static Task<HttpResponseMessage> SubmitMaintenanceAsync(
        this HttpClient client,
        int telescopeId,
        int start,
        int end,
        CancellationToken cancellationToken
    )
    {
        CreateMaintenanceWindowRequest request = new(PlanScenario.Dusk.AddMinutes(start), PlanScenario.Dusk.AddMinutes(end));
        return client.PostAsJsonAsync(PathOf(telescopeId), request, cancellationToken);
    }
    public static async Task<CreatedMaintenanceWindowResponse> CreateMaintenanceAsync(
        this HttpClient client,
        PlanScenario scenario,
        int start,
        int end,
        CancellationToken cancellationToken
    )
    {
        using HttpResponseMessage response = await client.SubmitMaintenanceAsync(scenario.TelescopeId, start, end, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreatedMaintenanceWindowResponse>(cancellationToken))!;
    }
}