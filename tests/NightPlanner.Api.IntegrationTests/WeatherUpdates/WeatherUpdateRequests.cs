using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.WeatherUpdates;
using NightPlanner.Api.Features.WeatherUpdates.Submit;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.IntegrationTests.WeatherUpdates;

internal static class WeatherUpdateRequests
{
    public static SubmitWeatherUpdateRequest CloudyHour(Guid updateId, int hour = 0, decimal cloudCover = 70m)
    {
        ForecastHour cloudy = new(PlanScenario.Dusk.AddHours(hour), cloudCover, Seeing: 0.8m, Humidity: 40m, WindSpeed: 5m);
        return new SubmitWeatherUpdateRequest(updateId, [cloudy]);
    }

    public static HttpClient CreateOperator(this ApiFactory factory)
    {
        return factory.CreateAuthenticatedClient(role: Roles.Operator);
    }
    public static Task<HttpResponseMessage> SubmitWeatherAsync(
        this HttpClient client,
        int siteId,
        object request,
        CancellationToken cancellationToken
    )
    {
        Uri uri = new(FormattableString.Invariant($"/api/sites/{siteId}/weather-updates"), UriKind.Relative);
        return client.PostAsJsonAsync(uri, request, cancellationToken);
    }
    public static async Task<Guid> SubmitCloudyHourAsync(
        this HttpClient client,
        int siteId,
        CancellationToken cancellationToken,
        int hour = 0,
        decimal cloudCover = 70m
    )
    {
        Guid updateId = Guid.NewGuid();
        using HttpResponseMessage response = await client.SubmitWeatherAsync(siteId, CloudyHour(updateId, hour, cloudCover), cancellationToken);
        response.EnsureSuccessStatusCode();
        return updateId;
    }
    public static async Task<WeatherUpdateResponse> GetWeatherUpdateAsync(this HttpClient client, Guid updateId, CancellationToken cancellationToken)
    {
        Uri uri = new($"/api/weather-updates/{updateId}", UriKind.Relative);
        return await client.GetFromJsonAsync<WeatherUpdateResponse>(uri, cancellationToken) ?? throw new JsonException("The update is empty.");
    }
    public static async Task<int> RunJobsAsync(this ApiFactory factory, CancellationToken cancellationToken)
    {
        JobRunner runner = factory.Services.GetRequiredService<JobRunner>();
        int runs = 0;
        while(await runner.RunNextAsync(cancellationToken))
        {
            runs++;
        }
        return runs;
    }
}