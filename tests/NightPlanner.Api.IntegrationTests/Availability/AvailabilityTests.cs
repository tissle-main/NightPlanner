using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Availability;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.MaintenanceWindows;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.IntegrationTests.Availability;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class AvailabilityTests(ApiFactory thisFactory)
{
    #region Static
    private const string Range = "from=2099-03-14T00:00:00Z&to=2099-05-01T00:00:00Z";

    private static Uri Path(PlanScenario scenario, string parameters)
    {
        return new Uri($"/api/availability?capabilities={scenario.Capability}&{parameters}", UriKind.Relative);
    }
    private static async Task<string> FindAsync(
        HttpClient client,
        PlanScenario scenario,
        string parameters,
        CancellationToken cancellationToken
    )
    {
        AvailabilityResponse? found = await client.GetFromJsonAsync<AvailabilityResponse>(Path(scenario, parameters), cancellationToken);
        IEnumerable<string> intervals = found!.Items.Select(
            i => string.Create(CultureInfo.InvariantCulture, $"{i.SiteId}/{i.TelescopeId}/{i.InstrumentId} {i.Start:dd HH:mm}-{i.End:HH:mm}")
        );
        return string.Join(", ", intervals);
    }
    private static string Expected(PlanScenario scenario, string interval)
    {
        return FormattableString.Invariant($"{scenario.SiteId}/{scenario.TelescopeId}/{scenario.InstrumentId} {interval}");
    }
    #endregion

    #region Instance
    private async Task AddNightsAsync(PlanScenario scenario, int count, int firstWithForecast, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = await db.Sites.SingleAsync(s => s.Id == scenario.SiteId, cancellationToken);
        Telescope telescope = await db.Telescopes.SingleAsync(t => t.Id == scenario.TelescopeId, cancellationToken);
        Instrument instrument = await db.Instruments.SingleAsync(i => i.Id == scenario.InstrumentId, cancellationToken);
        for(int day = 1; day <= count; day++)
        {
            DateTimeOffset dusk = PlanScenario.Dusk.AddDays(day);
            Night night = new(site, dusk, dusk.AddHours(1));
            night.Install(instrument, telescope);
            db.Nights.Add(night);
            if(day >= firstWithForecast)
            {
                db.WeatherForecastHours.Add(new WeatherForecastHour(site.Id, dusk, cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m));
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    [Test]
    public async Task Get_SkipsPublishedAssignments_ButNotDraftOnes(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);

        //Act
        string before = await FindAsync(client, scenario, $"minDuration=60&{Range}", cancellationToken);
        using HttpResponseMessage published = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        string after = await FindAsync(client, scenario, $"minDuration=60&{Range}", cancellationToken);

        //Assert
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(before).IsEqualTo(Expected(scenario, "14 22:00-02:00"));
        await Assert.That(after).IsEqualTo(Expected(scenario, "14 23:00-02:00"));
    }

    [Test]
    public async Task Get_AppliesWeatherAndRange(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        const string PartOfNight = "minDuration=30&from=2099-03-14T22:30:00Z&to=2099-03-15T00:15:00Z";

        //Act
        string suitable = await FindAsync(client, scenario, $"{PartOfNight}&maxCloudCover=10&maxSeeing=0.8", cancellationToken);
        string cloudy = await FindAsync(client, scenario, $"{PartOfNight}&maxCloudCover=9.9", cancellationToken);
        string blurred = await FindAsync(client, scenario, $"{PartOfNight}&maxSeeing=0.7", cancellationToken);

        //Assert
        await Assert.That(suitable).IsEqualTo(Expected(scenario, "14 22:30-00:15"));
        await Assert.That(cloudy).IsEqualTo("");
        await Assert.That(blurred).IsEqualTo("");
    }

    [Test]
    public async Task Get_SkipsMaintenance(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);

        //Act
        await telescopeOperator.CreateMaintenanceAsync(scenario, start: 60, end: 90, cancellationToken);
        string found = await FindAsync(client, scenario, $"minDuration=60&{Range}", cancellationToken);

        //Assert
        await Assert.That(found).IsEqualTo($"{Expected(scenario, "14 22:00-23:00")}, {Expected(scenario, "14 23:30-02:00")}");
    }

    [Test]
    public async Task Get_RequiresVisibility_OnlyForGivenTarget(CancellationToken cancellationToken)
    {
        //Arrange: the target is visible only on the first of two nights.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await AddNightsAsync(scenario, count: 1, firstWithForecast: 1, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        string target = string.Create(CultureInfo.InvariantCulture, $"minDuration=60&{Range}&targetId={scenario.TargetId}");

        //Act
        string any = await FindAsync(client, scenario, $"minDuration=60&{Range}", cancellationToken);
        string visible = await FindAsync(client, scenario, target, cancellationToken);

        //Assert
        await Assert.That(any).IsEqualTo($"{Expected(scenario, "14 22:00-02:00")}, {Expected(scenario, "15 22:00-23:00")}");
        await Assert.That(visible).IsEqualTo(Expected(scenario, "14 22:00-02:00"));
    }

    [Test]
    public async Task Get_MergesSites_InOrderOfStart(CancellationToken cancellationToken)
    {
        //Arrange: the night of the second site starts an hour earlier.
        PlanScenario first = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario second = await PlanScenario.CreateAsync(thisFactory, cancellationToken, PlanScenario.Dusk.AddHours(-1), first.Capability);
        PlanScenario third = await PlanScenario.CreateAsync(thisFactory, cancellationToken, sharedCapability: first.Capability);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        string all = await FindAsync(client, first, $"minDuration=60&{Range}", cancellationToken);
        string limited = await FindAsync(client, first, $"minDuration=60&{Range}&limit=2", cancellationToken);

        //Assert
        string expected = $"{Expected(second, "14 21:00-01:00")}, {Expected(first, "14 22:00-02:00")}";
        await Assert.That(all).IsEqualTo($"{expected}, {Expected(third, "14 22:00-02:00")}");
        await Assert.That(limited).IsEqualTo(expected);
    }

    [Test]
    public async Task Get_ReadsFurtherNights_UntilLimitIsReached(CancellationToken cancellationToken)
    {
        //Arrange: 21 nights are more than two batches; only the first one and the nights after the 17th have a forecast.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await AddNightsAsync(scenario, count: 20, firstWithForecast: 18, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        string found = await FindAsync(client, scenario, $"minDuration=60&{Range}&limit=3", cancellationToken);

        //Assert: the 18th night after 14 March begins on 1 April.
        string[] expected =
        [
            Expected(scenario, "14 22:00-02:00"),
            Expected(scenario, "01 22:00-23:00"),
            Expected(scenario, "02 22:00-23:00"),
        ];
        await Assert.That(found).IsEqualTo(string.Join(", ", expected));
    }

    [Test]
    public async Task Get_RequiresAllCapabilities_InBothForms(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        string parameters = $"minDuration=60&{Range}";

        //Act
        string repeated = await FindAsync(client, scenario, $"capabilities={scenario.Capability}&{parameters}", cancellationToken);
        string missing = await FindAsync(client, scenario, $"capabilities=missing&{parameters}", cancellationToken);
        Uri listPath = new($"/api/availability?capabilities={scenario.Capability},missing&{parameters}", UriKind.Relative);
        AvailabilityResponse? list = await client.GetFromJsonAsync<AvailabilityResponse>(listPath, cancellationToken);

        //Assert
        await Assert.That(repeated).IsEqualTo(Expected(scenario, "14 22:00-02:00"));
        await Assert.That(missing).IsEqualTo("");
        await Assert.That(list?.Items.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("from", null, RequestErrors.FieldRequiredCode)]
    [Arguments("to", null, RequestErrors.FieldRequiredCode)]
    [Arguments("minDuration", null, RequestErrors.FieldRequiredCode)]
    [Arguments("minDuration", 0, AvailabilityCodes.DurationInvalid)]
    [Arguments("minDuration", AvailabilityQuery.MaxDurationMinutes + 1, AvailabilityCodes.DurationInvalid)]
    [Arguments("limit", 0, AvailabilityCodes.LimitInvalid)]
    [Arguments("limit", AvailabilityQuery.MaxLimit + 1, AvailabilityCodes.LimitInvalid)]
    [Arguments("maxCloudCover", (int)Limits.PercentMax + 1, ErrorCodes.ObMaxCloudCoverInvalid)]
    [Arguments("maxSeeing", 0, ErrorCodes.ObMaxSeeingInvalid)]
    public async Task Get_ReportsInvalidParameter(string name, int? value, string code, CancellationToken cancellationToken)
    {
        //Arrange: a valid request in which one parameter is replaced or missing.
        Dictionary<string, string?> parameters = new()
        {
            ["from"] = "2099-03-14T00:00:00Z",
            ["to"] = "2099-05-01T00:00:00Z",
            ["minDuration"] = "60",
            [name] = value?.ToString(CultureInfo.InvariantCulture),
        };
        string query = string.Join('&', parameters.Where(p => p.Value is not null).Select(p => $"{p.Key}={p.Value}"));
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/availability?{query}", UriKind.Relative), cancellationToken);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        IEnumerable<string> errors = problem.GetProperty(ProblemResults.ErrorsExtension).EnumerateArray().Select(
            e => $"{e.GetProperty("path").GetString()}:{e.GetProperty("code").GetString()}"
        );
        string reported = string.Join(' ', errors);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(reported).IsEqualTo($"{name}:{code}");
    }

    [Test]
    [Arguments("from=2099-03-14T22:00:00Z&to=2099-03-14T22:00:00Z", HttpStatusCode.UnprocessableEntity, ErrorCodes.IntervalEmpty)]
    [Arguments("from=2099-03-14T22:00:30Z&to=2099-03-14T23:00:00Z", HttpStatusCode.UnprocessableEntity, ErrorCodes.TimeNotWholeMinute)]
    [Arguments($"{Range}&targetId=2147483647", HttpStatusCode.NotFound, ObservationBlockCodes.TargetNotFound)]
    public async Task Get_RejectsBadRangeOrTarget(string parameters, HttpStatusCode status, string code, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Uri path = new($"/api/availability?minDuration=60&{parameters}", UriKind.Relative);

        //Act
        using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);
        string? actual = await response.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert.That(actual).IsEqualTo(code);
    }

    [Test]
    [Arguments(Roles.PrincipalInvestigator)]
    [Arguments(Roles.Operator)]
    [Arguments(Roles.Analyst)]
    public async Task Get_IsForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: role);

        //Act
        Uri path = new($"/api/availability?minDuration=60&{Range}", UriKind.Relative);
        using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}