using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ChangeDependenciesTests(ApiFactory thisFactory)
{
    #region Static
    private const int ConcurrentPairs = 20;
    #endregion

    #region Instance
    private HttpClient ClientFor(ProgramScenario scenario)
    {
        return thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
    }

    [Test]
    public async Task Change_ReplacesDependenciesAndTheirLag(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<int> ids = await client.SubmitForIdsAsync(
            programId: scenario.ProgramId,
            blocks: [scenario.Block(), scenario.Block(), scenario.Block()],
            cancellationToken: cancellationToken
        );
        await client.ChangeDependenciesAsync(ids[0], [ids[1]], cancellationToken, lagMinutes: 5);

        //Act
        HttpResponseMessage response = await client.ChangeDependenciesAsync(ids[0], [ids[1], ids[2]], cancellationToken, lagMinutes: 10);
        ObservationBlockResponse? block = await response.Content.ReadFromJsonAsync<ObservationBlockResponse>(cancellationToken);
        List<string> dependencies = block!.Dependencies.Select(d => FormattableString.Invariant($"{d.PredecessorId}+{d.LagMinutes}")).ToList();

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(string.Join(',', dependencies)).IsEqualTo(FormattableString.Invariant($"{ids[1]}+10,{ids[2]}+10"));
    }

    [Test]
    public async Task Change_ReturnsCycleThroughStoredDependencies(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<int> ids = await client.SubmitForIdsAsync(
            programId: scenario.ProgramId,
            blocks: [scenario.Block(), scenario.Block(), scenario.Block()],
            cancellationToken: cancellationToken
        );
        await client.ChangeDependenciesAsync(ids[1], [ids[0]], cancellationToken);
        await client.ChangeDependenciesAsync(ids[2], [ids[1]], cancellationToken);

        //Act
        HttpResponseMessage response = await client.ChangeDependenciesAsync(ids[0], [ids[2]], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(problem.Code()).IsEqualTo(ErrorCodes.DependencyCycle);
        await Assert.That(problem.GetProperty("cycle").Join()).IsEqualTo(
            expected: FormattableString.Invariant($"{ids[0]},{ids[2]},{ids[1]},{ids[0]}")
        );
    }

    [Test]
    public async Task Change_ReturnsCycle_WhenBlockDependsOnItself(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<int> ids = await client.SubmitForIdsAsync(scenario.ProgramId, [scenario.Block()], cancellationToken);

        //Act
        HttpResponseMessage response = await client.ChangeDependenciesAsync(ids[0], [ids[0]], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(problem.GetProperty("cycle").Join()).IsEqualTo(FormattableString.Invariant($"{ids[0]},{ids[0]}"));
    }

    [Test]
    public async Task Change_AllowsOnlyOneOfTwoOppositeConcurrentChanges(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        List<int> ids = await client.SubmitForIdsAsync(
            programId: scenario.ProgramId,
            blocks: Enumerable.Range(0, 2 * ConcurrentPairs).Select(_ => scenario.Block()).ToList(),
            cancellationToken: cancellationToken
        );

        //Act
        List<int> accepted = [];
        for(int pair = 0; pair < ConcurrentPairs; pair++)
        {
            int first = ids[2 * pair];
            int second = ids[2 * pair + 1];
            Task<HttpResponseMessage> forward = client.ChangeDependenciesAsync(first, [second], cancellationToken);
            Task<HttpResponseMessage> backward = client.ChangeDependenciesAsync(second, [first], cancellationToken);
            HttpResponseMessage[] responses = await Task.WhenAll(forward, backward);
            accepted.Add(responses.Count(r => r.IsSuccessStatusCode));
        }

        //Assert
        await Assert.That(string.Join(',', accepted)).IsEqualTo(string.Join(',', Enumerable.Repeat(1, ConcurrentPairs)));
    }

    [Test]
    public async Task Change_ReturnsConflict_WhenBlockIsNotPending(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        int withdrawn = await scenario.StoreBlockAsync(thisFactory, withdrawn: true, cancellationToken);

        //Act
        HttpResponseMessage response = await client.ChangeDependenciesAsync(withdrawn, [], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.Code()).IsEqualTo(ErrorCodes.ObInvalidTransition);
    }

    [Test]
    public async Task Change_RejectsPredecessorsThatCannotBeUsed(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        ProgramScenario other = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        HttpClient client = ClientFor(scenario);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        int withdrawn = await scenario.StoreBlockAsync(thisFactory, withdrawn: true, cancellationToken);
        int foreign = await other.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);

        //Act
        HttpResponseMessage unavailable = await client.ChangeDependenciesAsync(block, [withdrawn], cancellationToken);
        HttpResponseMessage otherProgram = await client.ChangeDependenciesAsync(block, [foreign], cancellationToken);
        HttpResponseMessage unknown = await client.ChangeDependenciesAsync(block, [int.MaxValue], cancellationToken);
        JsonElement unavailableProblem = await unavailable.ReadProblemAsync(cancellationToken);
        JsonElement otherProgramProblem = await otherProgram.ReadProblemAsync(cancellationToken);
        JsonElement unknownProblem = await unknown.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(unavailableProblem.Code()).IsEqualTo(ErrorCodes.DependencyPredecessorUnavailable);
        await Assert.That(otherProgramProblem.Code()).IsEqualTo(ErrorCodes.DependencyOtherProgram);
        await Assert.That(unknownProblem.Errors()).IsEqualTo($"dependencies[0].observationBlockId={ObservationBlockCodes.PredecessorNotFound}");
    }

    [Test]
    public async Task Change_Forbidden_ForBlockOfAnotherInvestigator(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        ProgramScenario other = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);

        //Act
        HttpResponseMessage response = await ClientFor(other).ChangeDependenciesAsync(block, [], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(problem.Code()).IsEqualTo(ErrorHandling.ForbiddenCode);
    }

    [Test]
    public async Task Change_ReturnsNotFound_ForUnknownBlock(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);

        //Act
        HttpResponseMessage response = await ClientFor(scenario).ChangeDependenciesAsync(int.MaxValue, [], cancellationToken);
        JsonElement problem = await response.ReadProblemAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.Code()).IsEqualTo(ObservationBlockCodes.NotFound);
    }
    #endregion
}