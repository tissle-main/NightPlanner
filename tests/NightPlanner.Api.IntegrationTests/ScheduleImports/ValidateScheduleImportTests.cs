using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NightPlanner.Api.Features.ScheduleImports;
using NightPlanner.Api.Features.ScheduleImports.Validate;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.IntegrationTests.ScheduleImports;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ValidateScheduleImportTests(ApiFactory thisFactory)
{
    #region Static
    private const string Path = "/api/schedule-imports/validate";
    private const long UnknownId = long.MaxValue;

    private static ImportedRecord Record(PlanScenario scenario, ObservationBlock block, int start, int end)
    {
        return new ImportedRecord(
            ObId: block.Id,
            TelescopeId: scenario.TelescopeId,
            InstrumentId: scenario.InstrumentId,
            Start: PlanScenario.Dusk.AddMinutes(start),
            End: PlanScenario.Dusk.AddMinutes(end)
        );
    }
    private static StringContent Json(string body)
    {
        return new StringContent(body, Encoding.UTF8, "application/json");
    }
    #endregion

    #region Instance
    private async Task<HttpResponseMessage> PostAsync(
        HttpContent content,
        CancellationToken cancellationToken,
        string query = "",
        string role = Roles.Planner
    )
    {
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: role);
        return await client.PostAsync(new Uri(Path + query, UriKind.Relative), content, cancellationToken);
    }

    [Test]
    public async Task Post_ReportsConflicts_WithoutChangingBlocks(CancellationToken cancellationToken)
    {
        //Arrange: example 2 of the specification, the blocks go in the order A, B, C, D, E.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario other = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock[] blocks = Enumerable.Range(0, 5).Select(_ => scenario.Block()).ToArray();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, blocks);
        ImportedRecord[] records =
        [
            Record(scenario, blocks[0], 0, 60),
            Record(scenario, blocks[1], 30, 90),
            Record(scenario, blocks[2], 60, 105),
            Record(scenario, blocks[3], 105, 150),
            Record(scenario, blocks[4], 15, 20),
            Record(scenario, blocks[3], 140, 200) with { TelescopeId = other.TelescopeId },
            Record(scenario, blocks[0], 60, 60),
            Record(scenario, blocks[0], 0, 60) with { ObId = UnknownId, TelescopeId = UnknownId, InstrumentId = UnknownId },
        ];
        string[] expectedInvalid =
        [
            $"6:{ErrorCodes.IntervalEmpty}",
            $"7:{ImportErrorCodes.BlockUnknown}+{ImportErrorCodes.TelescopeUnknown}+{ImportErrorCodes.InstrumentUnknown}",
        ];

        //Act
        using HttpResponseMessage response = await PostAsync(JsonContent.Create(records), cancellationToken);
        ImportReportResponse? report = await response.Content.ReadFromJsonAsync<ImportReportResponse>(cancellationToken);
        IEnumerable<string> onTelescopes = report!.TelescopeOverlaps.Items.Select(o => $"{o.First.Index}-{o.Second.Index}");
        IEnumerable<string> ofInstruments = report.InstrumentOverlaps.Items.Select(o => $"{o.First.Index}-{o.Second.Index}");
        IEnumerable<string> invalid = report.InvalidRecords.Items.Select(r => $"{r.Index}:{string.Join('+', r.Errors)}");
        ObservationBlock stored = await thisFactory.LoadBlockAsync(blocks[0].Id, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((report.RecordCount, report.ValidCount)).IsEqualTo((8, 6));
        await Assert.That(report.TelescopeOverlaps.Total).IsEqualTo(3);
        await Assert.That(string.Join(' ', onTelescopes)).IsEqualTo("0-4 0-1 1-2");
        await Assert.That(report.InstrumentOverlaps.Total).IsEqualTo(1);
        await Assert.That(string.Join(' ', ofInstruments)).IsEqualTo("3-5");
        await Assert.That(report.Duplicates.Items.Single().ObId).IsEqualTo(blocks[3].Id);
        await Assert.That(string.Join(' ', report.Duplicates.Items.Single().Records)).IsEqualTo("3 5");
        await Assert.That(string.Join(' ', invalid)).IsEqualTo(string.Join(' ', expectedInvalid));
        await Assert.That(stored.Status).IsEqualTo(ObservationBlockStatus.Pending);
    }

    [Test]
    public async Task Post_LimitsLists(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        ImportedRecord[] records = Enumerable.Repeat(Record(scenario, block, 0, 60), 4).ToArray();

        //Act
        using HttpResponseMessage response = await PostAsync(JsonContent.Create(records), cancellationToken, "?limit=2");
        ImportReportResponse? report = await response.Content.ReadFromJsonAsync<ImportReportResponse>(cancellationToken);

        //Assert
        await Assert.That(report!.TelescopeOverlaps.Total).IsEqualTo(6);
        await Assert.That(report.TelescopeOverlaps.Items.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Post_ReturnsEmptyReport_ForEmptyArray(CancellationToken cancellationToken)
    {
        //Act
        using HttpResponseMessage response = await PostAsync(Json("[]"), cancellationToken);
        ImportReportResponse? report = await response.Content.ReadFromJsonAsync<ImportReportResponse>(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(report!.RecordCount).IsEqualTo(0);
    }

    [Test]
    public async Task Post_ListsIncompleteRecords(CancellationToken cancellationToken)
    {
        //Act
        using HttpResponseMessage response = await PostAsync(Json("[null, {}]"), cancellationToken);
        ImportReportResponse? report = await response.Content.ReadFromJsonAsync<ImportReportResponse>(cancellationToken);
        IEnumerable<string> errors = report!.InvalidRecords.Items.SelectMany(r => r.Errors);

        //Assert
        await Assert.That(string.Join(' ', errors)).IsEqualTo($"{ImportErrorCodes.FieldMissing} {ImportErrorCodes.FieldMissing}");
    }

    [Test]
    [Arguments("")]
    [Arguments("{}")]
    [Arguments("[{\"obId\": 1}, ")]
    [Arguments("[{\"obId\": \"one\"}]")]
    public async Task Post_ReturnsBadRequest_ForMalformedBody(string body, CancellationToken cancellationToken)
    {
        //Act
        using HttpResponseMessage response = await PostAsync(Json(body), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ScheduleImportCodes.JsonInvalid);
    }

    [Test]
    [Arguments(0)]
    [Arguments(ValidateScheduleImportEndpoint.MaxLimit + 1)]
    public async Task Post_RejectsLimitOutOfRange(int limit, CancellationToken cancellationToken)
    {
        //Act
        using HttpResponseMessage response = await PostAsync(Json("[]"), cancellationToken, FormattableString.Invariant($"?limit={limit}"));

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ScheduleImportCodes.LimitInvalid);
    }

    [Test]
    [Arguments(ValidateScheduleImportEndpoint.MaxRecords, HttpStatusCode.OK)]
    [Arguments(ValidateScheduleImportEndpoint.MaxRecords + 1, HttpStatusCode.UnprocessableEntity)]
    public async Task Post_AcceptsUpToMaximumOfRecords(int count, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        //Arrange: distinct identifiers, so that all of them go to the database.
        IEnumerable<ImportedRecord> records = Enumerable.Range(1, count).Select(
            i => new ImportedRecord(i, TelescopeId: 1, InstrumentId: 1, PlanScenario.Dusk, PlanScenario.Dusk.AddHours(1))
        );
        string body = JsonSerializer.Serialize(records, JsonSerializerOptions.Web);

        //Act
        using HttpResponseMessage response = await PostAsync(Json(body), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Roles.Analyst)]
    [Arguments(Roles.Operator)]
    [Arguments(Roles.PrincipalInvestigator)]
    public async Task Post_IsForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Act
        using HttpResponseMessage response = await PostAsync(Json("[]"), cancellationToken, role: role);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}