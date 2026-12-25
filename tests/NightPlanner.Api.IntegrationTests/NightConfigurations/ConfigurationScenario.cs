using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.NightConfigurations;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.IntegrationTests.NightConfigurations;

internal sealed record ConfigurationScenario(PlanScenario Plan, int SecondTelescopeId, int SpareInstrumentId)
{
    #region Static
    public static async Task<ConfigurationScenario> CreateAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        //T1 with the installed camera and an empty T2, one port each. The camera and the spare instrument fit on both.
        PlanScenario plan = await PlanScenario.CreateAsync(factory, cancellationToken);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Telescope first = await db.Telescopes.SingleAsync(t => t.Id == plan.TelescopeId, cancellationToken);
        Telescope second = new(plan.SiteId, "T2", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: 1);
        db.Telescopes.Add(second);
        await db.SaveChangesAsync(cancellationToken);

        Instrument camera = await db.Instruments.SingleAsync(i => i.Id == plan.InstrumentId, cancellationToken);
        camera.AllowOn(second);
        Instrument spare = new(plan.SiteId, $"SPARE {plan.InstrumentId}", [$"spare-{plan.InstrumentId}"]);
        spare.AllowOn(first);
        spare.AllowOn(second);
        db.Instruments.Add(spare);
        await db.SaveChangesAsync(cancellationToken);
        return new ConfigurationScenario(plan, second.Id, spare.Id);
    }
    #endregion

    #region Instance
    public Uri Path
    {
        get => new(FormattableString.Invariant($"/api/sites/{Plan.SiteId}/nights/{PlanScenario.Date}/configuration"), UriKind.Relative);
    }

    public Task<HttpResponseMessage> ChangeAsync(
        HttpClient client,
        CancellationToken cancellationToken,
        params (int TelescopeId, int InstrumentId)[] installations
    )
    {
        var body = new
        {
            Installations = installations.Select(i => new InstallationResponse(i.TelescopeId, i.InstrumentId)),
        };
        return client.PutAsJsonAsync(Path, body, cancellationToken);
    }
    public async Task<string> ReadAsync(HttpClient client, CancellationToken cancellationToken)
    {
        NightConfigurationResponse? stored = await client.GetFromJsonAsync<NightConfigurationResponse>(Path, cancellationToken);
        return string.Join(' ', stored!.Installations.Select(i => $"{NameOf(i.InstrumentId)}@{(i.TelescopeId == SecondTelescopeId ? "T2" : "T1")}"));

        string NameOf(int instrumentId)
        {
            return instrumentId == SpareInstrumentId ? "spare" : "camera";
        }
    }
    #endregion
}