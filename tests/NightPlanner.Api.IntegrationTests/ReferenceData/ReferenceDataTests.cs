using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.IntegrationTests.ReferenceData;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ReferenceDataTests(ApiFactory thisFactory)
{
    #region Static
    private static string UniqueName(string prefix)
    {
        return $"{prefix} {Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}";
    }
    #endregion

    #region Instance
    private readonly HttpClient client = thisFactory.CreateAuthenticatedClient();

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        return await this.client.GetFromJsonAsync<T>(new Uri(path, UriKind.Relative), cancellationToken);
    }

    [Test]
    public async Task GetTelescopeAndInstrument_ReturnStoredValues(CancellationToken cancellationToken)
    {
        //Arrange
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = new(UniqueName("Site"), "UTC");
        db.Sites.Add(site);
        await db.SaveChangesAsync(cancellationToken);
        Telescope telescope = new(site.Id, "T1", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: 2);
        db.Telescopes.Add(telescope);
        await db.SaveChangesAsync(cancellationToken);
        Instrument instrument = new(site.Id, UniqueName("IMG"), ["imaging", "filter:R"]);
        instrument.AllowOn(telescope);
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync(cancellationToken);
        TelescopeResponse expectedTelescope = new(
            Id: telescope.Id,
            SiteId: site.Id,
            Name: "T1",
            ChangeOverMinutes: 15,
            SlewRateDegPerMin: 10d,
            SettleMinutes: 2,
            Ports: 2
        );

        //Act
        TelescopeResponse? telescopeResponse = await GetAsync<TelescopeResponse>($"/api/telescopes/{telescope.Id}", cancellationToken);
        InstrumentResponse? instrumentResponse = await GetAsync<InstrumentResponse>($"/api/instruments/{instrument.Id}", cancellationToken);
        List<TelescopeResponse>? telescopes = await GetAsync<List<TelescopeResponse>>("/api/telescopes", cancellationToken);
        List<InstrumentResponse>? instruments = await GetAsync<List<InstrumentResponse>>("/api/instruments", cancellationToken);

        //Assert
        await Assert.That(telescopeResponse).IsEqualTo(expectedTelescope);
        await Assert.That(instrumentResponse).IsNotNull();
        await Assert.That(string.Join(',', instrumentResponse!.Capabilities)).IsEqualTo("filter:R,imaging");
        await Assert.That(instrumentResponse.TelescopeIds.Single()).IsEqualTo(telescope.Id);
        await Assert.That(telescopes).IsNotNull();
        await Assert.That(instruments).IsNotNull();
        await Assert.That(telescopes!.Any(t => t.Id == telescope.Id)).IsTrue();
        await Assert.That(instruments!.Any(i => i.Id == instrument.Id)).IsTrue();
    }

    [Test]
    public async Task GetProgram_ReturnsQuota(CancellationToken cancellationToken)
    {
        //Arrange
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = new(UniqueName("Program"), ProgramCategory.B, "pi-1", allocatedMinutes: 600);
        program.Reserve(150);
        db.Programs.Add(program);
        await db.SaveChangesAsync(cancellationToken);

        //Act
        string body = await this.client.GetStringAsync(new Uri($"/api/programs/{program.Id}", UriKind.Relative), cancellationToken);
        PageResponse<ProgramResponse>? page = await GetAsync<PageResponse<ProgramResponse>>("/api/programs?page=1&pageSize=1", cancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);

        //Assert
        await Assert.That(document.RootElement.GetProperty("category").GetString()).IsEqualTo("B");
        await Assert.That(document.RootElement.GetProperty("remainingMinutes").GetInt32()).IsEqualTo(450);
        await Assert.That(page).IsNotNull();
        await Assert.That(page!.Items.Count).IsEqualTo(1);
        await Assert.That(page.Total).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    [Arguments("/api/telescopes/-1", HttpStatusCode.NotFound, TelescopesEndpoints.TelescopeNotFoundCode)]
    [Arguments("/api/instruments/-1", HttpStatusCode.NotFound, InstrumentsEndpoints.InstrumentNotFoundCode)]
    [Arguments("/api/programs/-1", HttpStatusCode.NotFound, ProgramsEndpoints.ProgramNotFoundCode)]
    [Arguments("/api/programs?page=0", HttpStatusCode.UnprocessableEntity, PageRequest.InvalidCode)]
    [Arguments("/api/programs?pageSize=501", HttpStatusCode.UnprocessableEntity, PageRequest.InvalidCode)]
    public async Task Get_ReturnsProblemWithCode(string path, HttpStatusCode expectedStatus, string expectedCode, CancellationToken cancellationToken)
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        JsonElement? code = problem?.Extensions["code"] as JsonElement?;

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(code?.GetString()).IsEqualTo(expectedCode);
    }
    #endregion
}