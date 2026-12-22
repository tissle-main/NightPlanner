using NightPlanner.DataGen.Tests.Fakes;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.DataGen.Tests;

public sealed class TimelineTests
{
    #region Static
    private static readonly DateTimeOffset Now = new(GenerationOptions.DefaultDate, TimeOnly.MinValue, TimeSpan.Zero);
    #endregion

    #region Instance
    [Test]
    public async Task Plans_ArePublishedBeforeNowAndBeforeTheirNight()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        Dictionary<int, Night> nights = data.Nights.ToDictionary(n => n.Id);

        //Act
        List<Guid> createdLate = data.Plans.Where(p => p.CreatedAt > Now || p.CreatedAt >= nights[p.NightId].Start).Select(p => p.Id).ToList();
        List<Guid> publishedLate = data.Plans.Where(p => p.PublishedAt > Now || p.PublishedAt < p.CreatedAt).Select(p => p.Id).ToList();
        List<Guid> closedLate = data.Plans.Where(p => p.ClosedAt > Now).Select(p => p.Id).ToList();
        IEnumerable<NightPlan> published = data.Plans.Where(p => p.Status == NightPlanStatus.Published);
        List<Guid> publishedForStartedNight = published.Where(p => nights[p.NightId].Start < Now).Select(p => p.Id).ToList();

        //Assert
        await Assert.That(createdLate).IsEmpty();
        await Assert.That(publishedLate).IsEmpty();
        await Assert.That(closedLate).IsEmpty();
        await Assert.That(publishedForStartedNight).IsEmpty();
    }

    [Test]
    public async Task Blocks_AreCompletedBeforeNow()
    {
        //Act
        List<ObservationBlock> completed = DataSets.Medium.ObservationBlocks.Where(b => b.Status == ObservationBlockStatus.Completed).ToList();
        List<int> completedLate = completed.Where(b => b.CompletedAt > Now).Select(b => b.Id).ToList();

        //Assert
        await Assert.That(completed).IsNotEmpty();
        await Assert.That(completedLate).IsEmpty();
    }

    [Test]
    public async Task Blocks_AreSubmittedBeforeNowAndBeforeTheirPlan()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        Dictionary<int, ObservationBlock> blocks = data.ObservationBlocks.ToDictionary(b => b.Id);

        //Act
        List<int> submittedLate = data.ObservationBlocks.Where(b => b.SubmittedAt >= Now).Select(b => b.Id).ToList();
        IEnumerable<NightPlan> tooEarly = data.Plans.Where(p => p.Assignments.Any(a => blocks[a.ObservationBlockId].SubmittedAt >= p.CreatedAt));
        List<Guid> plannedTooEarly = tooEarly.Select(p => p.Id).ToList();

        //Assert
        await Assert.That(submittedLate).IsEmpty();
        await Assert.That(plannedTooEarly).IsEmpty();
    }
    #endregion
}