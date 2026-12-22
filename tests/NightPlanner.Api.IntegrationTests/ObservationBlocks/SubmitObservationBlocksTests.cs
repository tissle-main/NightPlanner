using System.Net;
using System.Text.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class SubmitObservationBlocksTests(ApiFactory thisFactory)
{
    #region Static
    private static async Task<int> CountBlocksAsync(HttpClient client, ProgramScenario scenario, CancellationToken cancellationToken)
    {
        string query = FormattableString.Invariant($"programId={scenario.ProgramId}");
        PageResponse<ObservationBlockResponse> page = await client.ListBlocksAsync(query, cancellationToken);
        return page.Total;
    }
    #endregion

    #region Instance
    private HttpClient ClientFor(ProgramScenario scenario)
    {
        return thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
    }

    [Test]
    public async Task Submit_StoresBatchWithDependenciesOnNewAndExistingBlocks(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<int> existing = await client.SubmitForIdsAsync(scenario.ProgramId, [scenario.Block()], cancellationToken);
        NewObservationBlock[] batch =
        [
            scenario.Block(
                clientKey: "second",
                dependencies:
                [
                    new NewDependency(ClientKey: "first", ObservationBlockId: null, LagMinutes: 30),
                    new NewDependency(ClientKey: null, ObservationBlockId: existing[0], LagMinutes: 0),
                ]
            ),
            scenario.Block("first"),
        ];

        //Act
        List<int> ids = await client.SubmitForIdsAsync(scenario.ProgramId, batch, cancellationToken);
        PageResponse<ObservationBlockResponse> page = await client.ListBlocksAsync(
            query: FormattableString.Invariant($"programId={scenario.ProgramId}"),
            cancellationToken: cancellationToken
        );
        ObservationBlockResponse second = page.Items.Single(b => b.Id == ids[0]);
        List<string> dependencies = second.Dependencies.Select(d => FormattableString.Invariant($"{d.PredecessorId}+{d.LagMinutes}")).ToList();

        //Assert
        await Assert.That(page.Total).IsEqualTo(3);
        await Assert.That(second.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(string.Join(',', dependencies)).IsEqualTo(FormattableString.Invariant($"{existing[0]}+0,{ids[1]}+30"));
    }

    [Test]
    public async Task Submit_ReturnsCycleOfSpecificationExample(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        NewObservationBlock[] batch =
        [
            scenario.Block("X", new NewDependency(ClientKey: "Z", ObservationBlockId: null, LagMinutes: 0)),
            scenario.Block("Y", new NewDependency(ClientKey: "X", ObservationBlockId: null, LagMinutes: 0)),
            scenario.Block("Z", new NewDependency(ClientKey: "Y", ObservationBlockId: null, LagMinutes: 0)),
        ];

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, batch, cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        int stored = await CountBlocksAsync(client, scenario, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(problem.Code()).IsEqualTo(ErrorCodes.DependencyCycle);
        await Assert.That(problem.GetProperty("cycle").Join()).IsEqualTo("X,Z,Y,X");
        await Assert.That(problem.GetProperty("type").GetString()).IsEqualTo("https://errors.nightplanner.example/dependency-cycle");
        await Assert.That(problem.GetProperty("traceId").GetString()).IsNotEmpty();
        await Assert.That(stored).IsEqualTo(0);
    }

    [Test]
    public async Task Submit_ReturnsCycle_WhenBlockDependsOnItself(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);

        //Act
        HttpResponseMessage response = await client.SubmitAsync(
            programId: scenario.ProgramId,
            blocks: [scenario.Block("X", new NewDependency(ClientKey: "X", ObservationBlockId: null, LagMinutes: 0))],
            cancellationToken: cancellationToken
        );
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(problem.GetProperty("cycle").Join()).IsEqualTo("X,X");
    }

    [Test]
    [NotInParallel]
    public async Task Submit_DoesNotResolveGuessedIdsOfBlocksOfSameBatch(CancellationToken cancellationToken)
    {
        //Alone (NotInParallel), so that no other test takes the identifiers that the request guesses.

        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        int last = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        NewObservationBlock[] batch =
        [
            scenario.Block(dependencies: new NewDependency(ClientKey: null, ObservationBlockId: last + 2, LagMinutes: 0)),
            scenario.Block(dependencies: new NewDependency(ClientKey: null, ObservationBlockId: last + 1, LagMinutes: 0)),
        ];

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, batch, cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        int stored = await CountBlocksAsync(client, scenario, cancellationToken);
        string[] lines =
        [
            $"observationBlocks[0].dependencies={ObservationBlockCodes.PredecessorNotFound}",
            $"observationBlocks[1].dependencies={ObservationBlockCodes.PredecessorNotFound}",
        ];
        string expected = string.Join('\n', lines);

        //Assert
        await Assert.That(problem.Errors()).IsEqualTo(expected);
        await Assert.That(stored).IsEqualTo(1);
    }

    [Test]
    public async Task Submit_ReportsFirstErrorOfEveryBlockAndStoresNothing(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        ProgramScenario other = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        int foreign = await other.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        int withdrawn = await scenario.StoreBlockAsync(thisFactory, withdrawn: true, cancellationToken);
        NewObservationBlock[] batch =
        [
            scenario.Block("valid"),
            scenario.Block() with
            {
                DurationMinutes = 4,
            },
            scenario.Block() with
            {
                TargetId = int.MaxValue,
            },
            scenario.Block() with
            {
                RequiredCapabilities = [scenario.Filter, other.Filter],
            },
            scenario.Block(dependencies: new NewDependency(ClientKey: null, ObservationBlockId: foreign, LagMinutes: 0)),
            scenario.Block(dependencies: new NewDependency(ClientKey: null, ObservationBlockId: withdrawn, LagMinutes: 0)),
            scenario.Block(dependencies: new NewDependency(ClientKey: null, ObservationBlockId: int.MaxValue, LagMinutes: 0)),
            scenario.Block(dependencies: new NewDependency(ClientKey: "valid", ObservationBlockId: null, LagMinutes: -1)),
        ];

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, batch, cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        int stored = await CountBlocksAsync(client, scenario, cancellationToken);
        string[] lines =
        [
            $"observationBlocks[1]={ErrorCodes.ObDurationInvalid}",
            $"observationBlocks[2].targetId={ObservationBlockCodes.TargetNotFound}",
            $"observationBlocks[3]={ErrorCodes.ObNoCapableInstrument}",
            $"observationBlocks[4].dependencies={ErrorCodes.DependencyOtherProgram}",
            $"observationBlocks[5].dependencies={ErrorCodes.DependencyPredecessorUnavailable}",
            $"observationBlocks[6].dependencies={ObservationBlockCodes.PredecessorNotFound}",
            $"observationBlocks[7].dependencies={ErrorCodes.DependencyLagInvalid}",
        ];
        string expected = string.Join('\n', lines);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(problem.Code()).IsEqualTo(ProblemResults.ValidationFailedCode);
        await Assert.That(problem.Errors()).IsEqualTo(expected);
        await Assert.That(stored).IsEqualTo(1);
    }

    [Test]
    public async Task Submit_ReportsShapeErrors(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        NewObservationBlock[] batch =
        [
            scenario.Block("A") with
            {
                DurationMinutes = null,
            },
            scenario.Block(
                clientKey: "A",
                dependencies:
                [
                    new NewDependency(ClientKey: "missing", ObservationBlockId: null, LagMinutes: 0),
                    new NewDependency(ClientKey: null, ObservationBlockId: null, LagMinutes: 0),
                ]
            ),
        ];

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, batch, cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        string[] lines =
        [
            $"observationBlocks[0].durationMinutes={RequestErrors.FieldRequiredCode}",
            $"observationBlocks[1].dependencies[1]={ObservationBlockCodes.DependencyReferenceInvalid}",
            $"observationBlocks[1].clientKey={ObservationBlockCodes.ClientKeyDuplicate}",
            $"observationBlocks[1].dependencies[0].clientKey={ObservationBlockCodes.ClientKeyUnknown}",
        ];
        string expected = string.Join('\n', lines);

        //Assert
        await Assert.That(problem.Errors()).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0)]
    [Arguments(SubmitObservationBlocksValidator.MaxBatchSize + 1)]
    public async Task Submit_Rejects_WhenBatchSizeIsOutOfRange(int size, CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<NewObservationBlock> batch = Enumerable.Repeat(scenario.Block(), size).ToList();

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, batch, cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(problem.Errors()).IsEqualTo($"observationBlocks={ObservationBlockCodes.BatchSizeInvalid}");
    }

    [Test]
    public async Task Submit_StoresLargestBatch(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        IEnumerable<int> numbers = Enumerable.Range(0, SubmitObservationBlocksValidator.MaxBatchSize);
        List<NewObservationBlock> batch = numbers.Select(i => scenario.Block(FormattableString.Invariant($"{i}"))).ToList();

        //Act
        List<int> ids = await client.SubmitForIdsAsync(scenario.ProgramId, batch, cancellationToken);

        //Assert
        await Assert.That(ids.Distinct().Count()).IsEqualTo(SubmitObservationBlocksValidator.MaxBatchSize);
    }

    [Test]
    public async Task Submit_KeepsLimitsExactly(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        NewObservationBlock block = scenario.Block() with
        {
            MaxSeeing = 0.001m,
            MaxCloudCover = 12.345m,
        };

        //Act
        await client.SubmitForIdsAsync(scenario.ProgramId, [block], cancellationToken);
        PageResponse<ObservationBlockResponse> page = await client.ListBlocksAsync(
            query: FormattableString.Invariant($"programId={scenario.ProgramId}"),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(page.Items[0].MaxSeeing).IsEqualTo(0.001m);
        await Assert.That(page.Items[0].MaxCloudCover).IsEqualTo(12.345m);
    }

    [Test]
    public async Task Submit_Forbidden_ForProgramOfAnotherInvestigator(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        ProgramScenario other = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(other);

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, [scenario.Block()], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);
        int stored = await CountBlocksAsync(client, scenario, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(problem.Code()).IsEqualTo(ErrorHandling.ForbiddenCode);
        await Assert.That(stored).IsEqualTo(0);
    }

    [Test]
    [Arguments(Roles.Planner)]
    [Arguments(Roles.Operator)]
    [Arguments(Roles.Analyst)]
    public async Task Submit_Forbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = thisFactory.CreateAuthenticatedClient(scenario.Owner, role);

        //Act
        HttpResponseMessage response = await client.SubmitAsync(scenario.ProgramId, [scenario.Block()], cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Submit_ReturnsNotFound_ForUnknownProgram(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);

        //Act
        HttpResponseMessage response = await client.SubmitAsync(int.MaxValue, [scenario.Block()], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.Code()).IsEqualTo(ProgramsEndpoints.ProgramNotFoundCode);
    }
    #endregion
}