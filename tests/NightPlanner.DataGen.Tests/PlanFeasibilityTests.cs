using NightPlanner.DataGen.Tests.Fakes;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Tests;

public sealed class PlanFeasibilityTests
{
    #region Static
    private static List<(NightPlan Plan, Assignment Assignment)> Assignments()
    {
        return DataSets.Medium.Plans.SelectMany(p => p.Assignments.Select(a => (p, a))).ToList();
    }
    #endregion

    #region Instance
    [Test]
    public async Task Plans_HaveNoOverlapsAndKeepChangeOverAndSlew()
    {
        //Arrange
        Dictionary<int, Telescope> telescopes = DataSets.Medium.Telescopes.ToDictionary(t => t.Id);
        Dictionary<int, Target> targets = DataSets.Medium.Targets.ToDictionary(t => t.Id);
        Dictionary<int, int> targetIds = DataSets.Medium.ObservationBlocks.ToDictionary(b => b.Id, b => b.TargetId);

        //Act
        List<Assignment> violations = [];
        foreach(IGrouping<(Guid Id, int TelescopeId), (NightPlan Plan, Assignment Assignment)> telescope in AssignmentsByTelescope())
        {
            List<Assignment> ordered = telescope.Select(a => a.Assignment).OrderBy(a => a.Start).ToList();
            for(int i = 1; i < ordered.Count; i++)
            {
                Telescope used = telescopes[telescope.Key.TelescopeId];
                int changeOver = ordered[i - 1].InstrumentId == ordered[i].InstrumentId ? 0 : used.ChangeOverMinutes;
                int gap = Math.Max(changeOver, SlewMinutes(used, ordered[i - 1], ordered[i]));
                DateTimeOffset earliestStart = ordered[i - 1].End.AddMinutes(gap);
                if(ordered[i].Start < earliestStart)
                {
                    violations.Add(ordered[i]);
                }
            }
        }

        //Assert
        await Assert.That(Assignments().Count).IsGreaterThan(1000);
        await Assert.That(violations).IsEmpty();

        int SlewMinutes(Telescope telescope, Assignment previous, Assignment next)
        {
            Target from = targets[targetIds[previous.ObservationBlockId]];
            Target to = targets[targetIds[next.ObservationBlockId]];
            if(from.Id == to.Id)
            {
                return 0;
            }
            return SlewTime.Minutes(
                from: new SkyDirection(from.RightAscensionDeg, from.DeclinationDeg),
                to: new SkyDirection(to.RightAscensionDeg, to.DeclinationDeg),
                slewRateDegPerMin: telescope.SlewRateDegPerMin,
                settleMinutes: telescope.SettleMinutes
            );
        }

        static IEnumerable<IGrouping<(Guid Id, int TelescopeId), (NightPlan Plan, Assignment Assignment)>> AssignmentsByTelescope()
        {
            return Assignments().GroupBy(a => (a.Plan.Id, a.Assignment.TelescopeId));
        }
    }

    [Test]
    public async Task Plans_AssignOnlyWhatIsPossible()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        Dictionary<int, ObservationBlock> blocks = data.ObservationBlocks.ToDictionary(b => b.Id);
        Dictionary<int, Night> nights = data.Nights.ToDictionary(n => n.Id);
        Dictionary<int, Instrument> instruments = data.Instruments.ToDictionary(i => i.Id);
        ILookup<(int, int), VisibilityWindow> windows = data.VisibilityWindows.ToLookup(w => (w.NightId, w.TargetId));
        Dictionary<(int, DateTimeOffset), WeatherForecastHour> weather = data.WeatherForecastHours.ToDictionary(w => (w.SiteId, w.Start));

        //Act
        List<int> violations = [];
        foreach((NightPlan plan, Assignment assignment) in Assignments())
        {
            Night night = nights[plan.NightId];
            ObservationBlock block = blocks[assignment.ObservationBlockId];
            bool hasDuration = assignment.Interval.DurationMinutes == block.DurationMinutes;
            bool insideNight = night.Interval.Contains(assignment.Interval);
            bool visible = windows[(night.Id, block.TargetId)].Any(w => w.Interval.Contains(assignment.Interval));
            bool startsInTime = block.EarliestStart is null || (block.EarliestStart <= assignment.Start && assignment.Start <= block.LatestStart);
            bool installed = night.Installations.Any(i => i.TelescopeId == assignment.TelescopeId && i.InstrumentId == assignment.InstrumentId);
            bool capable = instruments[assignment.InstrumentId].Covers(block.RequiredCapabilities);
            bool fits = hasDuration && insideNight && visible && startsInTime && installed && capable;
            DateTimeOffset start = assignment.Start;
            DateTimeOffset hour = new(start.Year, start.Month, start.Day, start.Hour, 0, 0, TimeSpan.Zero);
            for(; hour < assignment.End; hour = hour.AddHours(1))
            {
                WeatherForecastHour? forecast = weather.GetValueOrDefault((night.SiteId, hour));
                bool isOpen = forecast is not null && !forecast.IsSiteClosed;
                fits &= isOpen && forecast?.CloudCover <= block.MaxCloudCover && forecast.Seeing <= block.MaxSeeing;
            }
            if(!fits)
            {
                violations.Add(block.Id);
            }
        }

        //Assert
        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task ProgramMinutes_MatchScheduledAndCompletedBlocks()
    {
        //Arrange
        DataSet data = DataSets.Medium;
        ILookup<int, ObservationBlock> byProgram = data.ObservationBlocks.ToLookup(b => b.ProgramId!.Value);

        //Act
        IEnumerable<ScienceProgram> inconsistent = data.Programs.Where(p =>
        {
            int reserved = byProgram[p.Id].Where(b => b.Status == ObservationBlockStatus.Scheduled).Sum(b => b.DurationMinutes);
            int used = byProgram[p.Id].Where(b => b.Status == ObservationBlockStatus.Completed).Sum(b => b.DurationMinutes);
            return p.ReservedMinutes != reserved || p.UsedMinutes != used || p.UsedMinutes + p.ReservedMinutes > p.AllocatedMinutes;
        });
        List<int> wrong = inconsistent.Select(p => p.Id).ToList();
        HashSet<int> assigned = Assignments().Select(a => a.Assignment.ObservationBlockId).ToHashSet();
        IEnumerable<ObservationBlock> planned = data.ObservationBlocks.Where(b => b.Status != ObservationBlockStatus.Pending);
        bool allPlannedAreAssigned = planned.All(b => assigned.Contains(b.Id));

        //Assert
        await Assert.That(wrong).IsEmpty();
        await Assert.That(assigned.Count).IsEqualTo(Assignments().Count);
        await Assert.That(allPlannedAreAssigned).IsTrue();
    }
    #endregion
}