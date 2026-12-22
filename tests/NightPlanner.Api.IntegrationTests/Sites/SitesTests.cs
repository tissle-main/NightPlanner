using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.IntegrationTests.Sites;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class SitesTests(ApiFactory thisFactory)
{
    #region Static
    private static string UniqueSuffix()
    {
        return Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
    }
    #endregion

    #region Instance
    private readonly HttpClient client = thisFactory.CreateAuthenticatedClient();

    private async Task<Site> AddSiteAsync(string name, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = new(name, "UTC");
        db.Sites.Add(site);
        await db.SaveChangesAsync(cancellationToken);
        return site;
    }

    [Test]
    public async Task GetSites_ReturnsSitesOrderedByName(CancellationToken cancellationToken)
    {
        //Arrange
        string suffix = UniqueSuffix();
        Site zeta = await AddSiteAsync($"Zeta {suffix}", cancellationToken);
        Site alpha = await AddSiteAsync($"Alpha {suffix}", cancellationToken);

        //Act
        List<SiteResponse>? sites = await this.client.GetFromJsonAsync<List<SiteResponse>>(
            requestUri: new Uri("/api/sites", UriKind.Relative),
            cancellationToken: cancellationToken
        );
        List<int> ids = (sites ?? []).Where(s => s.Name.EndsWith(suffix, StringComparison.Ordinal)).Select(s => s.Id).ToList();

        //Assert
        await Assert.That(ids).Count().IsEqualTo(2);
        await Assert.That(ids[0]).IsEqualTo(alpha.Id);
        await Assert.That(ids[1]).IsEqualTo(zeta.Id);
    }

    [Test]
    public async Task GetSite_ReturnsSite(CancellationToken cancellationToken)
    {
        //Arrange
        Site site = await AddSiteAsync($"Paranal {UniqueSuffix()}", cancellationToken);

        //Act
        SiteResponse? response = await this.client.GetFromJsonAsync<SiteResponse>(
            requestUri: new Uri($"/api/sites/{site.Id}", UriKind.Relative),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(response).IsEqualTo(new SiteResponse(site.Id, site.Name, "UTC"));
    }

    [Test]
    public async Task GetSite_ReturnsProblemWithCode_WhenIdIsUnknown(CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(new Uri("/api/sites/-1", UriKind.Relative), cancellationToken);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        JsonElement? code = problem?.Extensions["code"] as JsonElement?;

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(code?.GetString()).IsEqualTo(SitesEndpoints.SiteNotFoundCode);
    }
    #endregion
}