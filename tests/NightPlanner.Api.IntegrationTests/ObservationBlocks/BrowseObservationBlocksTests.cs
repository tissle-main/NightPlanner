using System.Net;
using System.Text.Json;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class BrowseObservationBlocksTests(ApiFactory thisFactory)
{
    #region Instance
    private readonly HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);

    private async Task<(ProgramScenario Scenario, List<int> Ids)> SubmitThreeBlocksAsync(CancellationToken cancellationToken)
    {
        //Three blocks of 30, 60 and 90 minutes: the first needs only imaging, the last is time-critical and needs a second filter.
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        DateTimeOffset start = new(2026, 3, 14, 23, 0, 0, TimeSpan.Zero);
        NewObservationBlock[] batch =
        [
            scenario.Block() with
            {
                DurationMinutes = 30,
                RequiredCapabilities = ["imaging"],
            },
            scenario.Block() with
            {
                DurationMinutes = 90,
            },
            scenario.Block() with
            {
                DurationMinutes = 60,
                EarliestStart = start,
                LatestStart = start.AddHours(1),
            },
        ];
        HttpClient owner = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        List<int> ids = await owner.SubmitForIdsAsync(scenario.ProgramId, batch, cancellationToken);
        return (scenario, ids);
    }
    private async Task<string> ListIdsAsync(ProgramScenario scenario, string query, CancellationToken cancellationToken)
    {
        PageResponse<ObservationBlockResponse> page = await this.client.ListBlocksAsync(
            query: FormattableString.Invariant($"programId={scenario.ProgramId}&{query}"),
            cancellationToken: cancellationToken
        );
        return string.Join(',', page.Items.Select(b => b.Id));
    }

    [Test]
    public async Task List_AppliesFilters(CancellationToken cancellationToken)
    {
        //Arrange
        (ProgramScenario scenario, List<int> ids) = await SubmitThreeBlocksAsync(cancellationToken);
        int unrelatedInstrument = (await ProgramScenario.CreateAsync(thisFactory, cancellationToken)).InstrumentId;

        //Act
        string timeCritical = await ListIdsAsync(scenario, "timeCritical=true", cancellationToken);
        string notTimeCritical = await ListIdsAsync(scenario, "timeCritical=false", cancellationToken);
        string pending = await ListIdsAsync(scenario, "status=pending", cancellationToken);
        string completed = await ListIdsAsync(scenario, "status=Completed", cancellationToken);
        string ofTarget = await ListIdsAsync(scenario, FormattableString.Invariant($"targetId={scenario.TargetId}"), cancellationToken);
        string own = await ListIdsAsync(scenario, FormattableString.Invariant($"satisfiableBy={scenario.InstrumentId}"), cancellationToken);
        string unrelated = await ListIdsAsync(scenario, FormattableString.Invariant($"satisfiableBy={unrelatedInstrument}"), cancellationToken);
        string all = string.Join(',', ids);

        //Assert
        await Assert.That(timeCritical).IsEqualTo(FormattableString.Invariant($"{ids[2]}"));
        await Assert.That(notTimeCritical).IsEqualTo(FormattableString.Invariant($"{ids[0]},{ids[1]}"));
        await Assert.That(pending).IsEqualTo(all);
        await Assert.That(completed).IsEmpty();
        await Assert.That(ofTarget).IsEqualTo(all);
        await Assert.That(own).IsEqualTo(all);
        await Assert.That(unrelated).IsEqualTo(FormattableString.Invariant($"{ids[0]}"));
    }

    [Test]
    public async Task List_SortsAndPages(CancellationToken cancellationToken)
    {
        //Arrange
        (ProgramScenario scenario, List<int> ids) = await SubmitThreeBlocksAsync(cancellationToken);

        //Act
        string ascending = await ListIdsAsync(scenario, "sort=durationMinutes", cancellationToken);
        string descending = await ListIdsAsync(scenario, "sort=-durationMinutes", cancellationToken);
        string secondPage = await ListIdsAsync(scenario, "sort=durationMinutes&page=2&pageSize=2", cancellationToken);

        //Assert
        await Assert.That(ascending).IsEqualTo(FormattableString.Invariant($"{ids[0]},{ids[2]},{ids[1]}"));
        await Assert.That(descending).IsEqualTo(FormattableString.Invariant($"{ids[1]},{ids[2]},{ids[0]}"));
        await Assert.That(secondPage).IsEqualTo(FormattableString.Invariant($"{ids[1]}"));
    }

    [Test]
    [Arguments("status=unknown", HttpStatusCode.UnprocessableEntity, ObservationBlockCodes.StatusFilterInvalid)]
    [Arguments("status=1", HttpStatusCode.UnprocessableEntity, ObservationBlockCodes.StatusFilterInvalid)]
    [Arguments("sort=priority", HttpStatusCode.UnprocessableEntity, ObservationBlockCodes.SortInvalid)]
    [Arguments("pageSize=501", HttpStatusCode.UnprocessableEntity, PageRequest.InvalidCode)]
    [Arguments("satisfiableBy=-1", HttpStatusCode.NotFound, InstrumentsEndpoints.InstrumentNotFoundCode)]
    public async Task List_ReturnsProblemWithCode(
        string query,
        HttpStatusCode expectedStatus,
        string expectedCode,
        CancellationToken cancellationToken
    )
    {
        //Act
        HttpResponseMessage response = await this.client.GetAsync(new Uri($"/api/observation-blocks?{query}", UriKind.Relative), cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(problem.Code()).IsEqualTo(expectedCode);
    }

    [Test]
    public async Task Get_ReturnsBlockOrNotFound(CancellationToken cancellationToken)
    {
        //Arrange
        (ProgramScenario _, List<int> ids) = await SubmitThreeBlocksAsync(cancellationToken);
        Uri existing = new(FormattableString.Invariant($"/api/observation-blocks/{ids[2]}"), UriKind.Relative);

        //Act
        string body = await this.client.GetStringAsync(existing, cancellationToken);
        HttpResponseMessage missing = await this.client.GetAsync(new Uri("/api/observation-blocks/-1", UriKind.Relative), cancellationToken);
        JsonElement problem = await missing.ReadProblemAsync(cancellationToken);
        using JsonDocument block = JsonDocument.Parse(body);

        //Assert
        await Assert.That(block.RootElement.GetProperty("status").GetString()).IsEqualTo("Pending");
        await Assert.That(block.RootElement.GetProperty("timeCritical").GetBoolean()).IsTrue();
        await Assert.That(block.RootElement.GetProperty("durationMinutes").GetInt32()).IsEqualTo(60);
        await Assert.That(problem.Code()).IsEqualTo(ObservationBlockCodes.NotFound);
    }
    #endregion
}