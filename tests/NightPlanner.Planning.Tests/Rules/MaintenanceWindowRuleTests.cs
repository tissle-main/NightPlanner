using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Rules;

public sealed class MaintenanceWindowRuleTests
{
    [Test]
    [Arguments(0, "")]
    [Arguments(1, "I13:1")]
    [Arguments(90, "I13:1")]
    [Arguments(149, "I13:1")]
    [Arguments(150, "")]
    public async Task Maintenance_AllowsTouchingWindow(int start, string expected)
    {
        //Arrange: the window is 23:00-00:30.
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            MaintenanceWindows = [Nights.Maintenance(60, 150)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start));

        //Assert
        await Assert.That(violations).IsEqualTo(expected);
    }

    [Test]
    public async Task Maintenance_RejectsAssignmentAroundShortWindow_AndIgnoresOtherTelescopes()
    {
        //Arrange
        PlanningBlock block = Nights.Block(1);
        PlanningSnapshot own = Nights.Snapshot(block) with
        {
            MaintenanceWindows = [Nights.Maintenance(20, 25)],
        };
        PlanningSnapshot other = own with
        {
            MaintenanceWindows = [Nights.Maintenance(20, 25, telescope: 2)],
        };

        //Act
        string onOwn = Nights.Violations(own, Nights.Assignment(block, start: 0));
        string onOther = Nights.Violations(other, Nights.Assignment(block, start: 0));

        //Assert
        await Assert.That(onOwn).IsEqualTo("I13:1");
        await Assert.That(onOther).IsEqualTo("");
    }

    [Test]
    public async Task Maintenance_AppliesToTargetOfOpportunity()
    {
        //Arrange
        PlanningBlock block = Opportunities.Block(1, duration: 60, windowStart: 0, deadline: 120);
        PlanningSnapshot snapshot = Nights.Snapshot(block) with
        {
            MaintenanceWindows = [Nights.Maintenance(0, 30)],
        };

        //Act
        string violations = Nights.Violations(snapshot, Nights.Assignment(block, start: 0));

        //Assert
        await Assert.That(violations).IsEqualTo("I13:1");
    }

    [Test]
    public async Task Build_ReportsMaintenance_WhenWindowCoversNight()
    {
        //Arrange: the window began before the night and ends after it.
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1)) with
        {
            MaintenanceWindows = [Nights.Maintenance(-600, 2000)],
        };

        //Act
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, PlanningStrategies.Default, optimizeOrder: false, CancellationToken.None);

        //Assert
        await Assert.That(draft.Assignments).IsEmpty();
        await Assert.That(draft.Unscheduled.Single().Reason).IsEqualTo("MAINTENANCE");
    }

    [Test]
    public async Task Remove_TakesOnlyAssignmentsInsideWindow()
    {
        //Arrange
        PlanningBlock[] blocks = Enumerable.Range(1, 3).Select(ScheduledBlock).ToArray();
        PlanningSnapshot snapshot = Nights.Snapshot(blocks) with
        {
            MaintenanceWindows = [Nights.Maintenance(60, 120)],
        };
        List<DraftAssignment> planned = blocks.Select(
            selector: static DraftAssignment(PlanningBlock block, int index) =>
            {
                return new DraftAssignment(block.Id, Nights.Telescope, Nights.Imager, Nights.At(index * 60), Nights.At(index * 60 + 60));
            }
        ).ToList();

        //Act
        NightRemoval removal = NightReplanner.RemoveViolating(new PublishedNight(snapshot, planned), RuleCodes.Maintenance, CancellationToken.None);

        //Assert
        await Assert.That(removal.Removed.Select(r => $"{r.Assignment.BlockId}:{r.Rule}")).IsEquivalentTo(["2:I13"]);

        static PlanningBlock ScheduledBlock(int id)
        {
            return Nights.Block(id) with
            {
                Status = ObservationBlockStatus.Scheduled,
            };
        }
    }
}