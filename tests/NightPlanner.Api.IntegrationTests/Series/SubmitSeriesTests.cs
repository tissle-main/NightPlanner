using System.Globalization;
using System.Net;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Series;
using NightPlanner.Api.Features.Series.Submit;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.ObservationBlocks;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.IntegrationTests.Series;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class SubmitSeriesTests(ApiFactory thisFactory)
{
    #region Static
    private static readonly DateOnly Anchor = new(2099, 3, 14);
    #endregion

    #region Instance
    [Test]
    public async Task Submit_CreatesTimeCriticalInstances(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        SubmitSeriesRequest request = SeriesRequests.Example(scenario.TargetId, scenario.Filter, Anchor);

        //Act
        using HttpResponseMessage response = await client.SubmitSeriesAsync(scenario.ProgramId, request, cancellationToken);
        SeriesResponse created = await response.ReadSeriesAsync(cancellationToken);
        SeriesResponse stored = await client.GetSeriesAsync(created.Id, cancellationToken);
        string nights = string.Join(' ', stored.Items.Select(
            i => string.Create(CultureInfo.InvariantCulture, $"{i.Index}:{i.FirstNight:dd}-{i.LastNight:dd}")
        ));
        PageResponse<ObservationBlockResponse> critical = await client.ListBlocksAsync(
            query: FormattableString.Invariant($"programId={scenario.ProgramId}&timeCritical=true"),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location?.ToString()).IsEqualTo(FormattableString.Invariant($"/api/series/{created.Id}"));
        await Assert.That(nights).IsEqualTo("0:13-15 1:16-18 2:19-21 3:22-24");
        await Assert.That(stored.Statuses()).IsEqualTo("Pending Pending Pending Pending");
        await Assert.That(critical.Total).IsEqualTo(4);
        await Assert.That(critical.Items.All(b => b.TimeCritical && b.SeriesId == created.Id)).IsTrue();
    }

    [Test]
    public async Task Submit_IsForbidden_ForOthers(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient other = thisFactory.CreateAuthenticatedClient("another-pi", Roles.PrincipalInvestigator);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        SubmitSeriesRequest request = SeriesRequests.Example(scenario.TargetId, scenario.Filter, Anchor);

        //Act
        using HttpResponseMessage byOther = await other.SubmitSeriesAsync(scenario.ProgramId, request, cancellationToken);
        using HttpResponseMessage byPlanner = await planner.SubmitSeriesAsync(scenario.ProgramId, request, cancellationToken);

        //Assert
        await Assert.That(byOther.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(byPlanner.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Submit_StoresNothing_WhenRequestIsInvalid(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        SubmitSeriesRequest valid = SeriesRequests.Example(scenario.TargetId, scenario.Filter, Anchor);
        SubmitSeriesRequest[] invalid =
        [
            valid with
            {
                AnchorNight = null,
            },
            valid with
            {
                TargetId = int.MaxValue,
            },
            valid with
            {
                Instances = 1,
            },
            valid with
            {
                ToleranceNights = 2,
            },
            valid with
            {
                AnchorNight = new DateOnly(2020, 1, 1),
            },
            valid with
            {
                DurationMinutes = 0,
            },
            valid with
            {
                RequiredCapabilities = ["teleportation"],
            },
        ];

        //Act
        List<string?> codes = [];
        foreach(SubmitSeriesRequest request in invalid)
        {
            using HttpResponseMessage response = await client.SubmitSeriesAsync(scenario.ProgramId, request, cancellationToken);
            codes.Add(response.StatusCode == HttpStatusCode.UnprocessableEntity ? await response.ReadCodeAsync(cancellationToken) : null);
        }
        PageResponse<ObservationBlockResponse> blocks = await client.ListBlocksAsync(
            query: FormattableString.Invariant($"programId={scenario.ProgramId}"),
            cancellationToken: cancellationToken
        );

        //Assert
        string[] expected =
        [
            ProblemResults.ValidationFailedCode,
            ObservationBlockCodes.TargetNotFound,
            ErrorCodes.SeriesInstancesInvalid,
            ErrorCodes.SeriesToleranceInvalid,
            ErrorCodes.SeriesAnchorTooEarly,
            ErrorCodes.ObDurationInvalid,
            ErrorCodes.ObNoCapableInstrument,
        ];
        await Assert.That(string.Join('\n', codes)).IsEqualTo(string.Join('\n', expected));
        await Assert.That(blocks.Total).IsEqualTo(0);
    }
    #endregion
}