using System.Net.Http.Json;
using NightPlanner.Api.Features.Series;
using NightPlanner.Api.Features.Series.Submit;

namespace NightPlanner.Api.IntegrationTests.Series;

internal static class SeriesRequests
{
    public static SubmitSeriesRequest Example(int targetId, string capability, DateOnly anchor)
    {
        //K, P and T of example 8 of the specification.
        return new SubmitSeriesRequest(
            TargetId: targetId,
            DurationMinutes: 60,
            RequiredCapabilities: [capability],
            MaxCloudCover: 30m,
            MaxSeeing: 1.2m,
            Instances: 4,
            PeriodNights: 3,
            ToleranceNights: 1,
            AnchorNight: anchor
        );
    }

    public static Task<HttpResponseMessage> SubmitSeriesAsync(
        this HttpClient client,
        int programId,
        SubmitSeriesRequest request,
        CancellationToken cancellationToken
    )
    {
        Uri uri = new(FormattableString.Invariant($"/api/programs/{programId}/series"), UriKind.Relative);
        return client.PostAsJsonAsync(uri, request, cancellationToken);
    }
    public static async Task<SeriesResponse> ReadSeriesAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();
        SeriesResponse? series = await response.Content.ReadFromJsonAsync<SeriesResponse>(cancellationToken);
        return series!;
    }
    public static async Task<SeriesResponse> GetSeriesAsync(this HttpClient client, int seriesId, CancellationToken cancellationToken)
    {
        Uri uri = new(FormattableString.Invariant($"/api/series/{seriesId}"), UriKind.Relative);
        SeriesResponse? series = await client.GetFromJsonAsync<SeriesResponse>(uri, cancellationToken);
        return series!;
    }
    public static string Statuses(this SeriesResponse series)
    {
        return string.Join(' ', series.Items.Select(i => i.Status));
    }
}