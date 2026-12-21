using System.Net;
using NightPlanner.Api.IntegrationTests.Infrastructure;

namespace NightPlanner.Api.IntegrationTests.Health;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class HealthTests(ApiFactory factory)
{
    private readonly HttpClient client = factory.CreateClient();

    [Test]
    public async Task HealthLiveIsHealthy(CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(new Uri("/health/live", UriKind.Relative), cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(body).IsEqualTo("Healthy");
    }

    [Test]
    public async Task HealthReadyIsHealthy_WhenDatabaseIsReachable(CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(new Uri("/health/ready", UriKind.Relative), cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(body).IsEqualTo("Healthy");
    }
}