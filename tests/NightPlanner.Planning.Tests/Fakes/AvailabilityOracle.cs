using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Availability;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class AvailabilityOracle
{
    private const int ProbeId = 9_999;
    private const int AlwaysVisibleTarget = 9_999;

    public static IReadOnlyList<(int InstrumentId, DateTimeOffset Start)> FindStarts(PublishedNight night, AvailabilityRequest request)
    {
        //Tries every minute on every installed instrument with a target of opportunity of the requested duration.
        PlanningBlock probe = Nights.Block(ProbeId, request.MinDurationMinutes, target: request.TargetId ?? AlwaysVisibleTarget) with
        {
            ProgramId = null,
            RequiredCapabilities = request.RequiredCapabilities,
            MaxCloudCover = request.MaxCloudCover ?? 100m,
            MaxSeeing = request.MaxSeeing ?? decimal.MaxValue,
        };
        PlanningSnapshot snapshot = night.Snapshot;
        VisibilityWindow allNight = new(AlwaysVisibleTarget, nightId: 1, snapshot.Night.Start, snapshot.Night.End);
        snapshot = snapshot with
        {
            Blocks = [..snapshot.Blocks, probe],
            VisibilityWindows = [..snapshot.VisibilityWindows, allNight],
        };
        List<(int InstrumentId, DateTimeOffset Start)> starts = [];
        foreach(PlanningTelescope telescope in snapshot.Telescopes)
        {
            foreach(PlanningInstrument instrument in telescope.InstalledInstruments)
            {
                for(DateTimeOffset start = snapshot.Night.Start; start < snapshot.Night.End; start = start.AddMinutes(1))
                {
                    DraftAssignment placed = new(ProbeId, telescope.Id, instrument.Id, start, start.AddMinutes(request.MinDurationMinutes));
                    if(IsPossible(placed))
                    {
                        starts.Add((instrument.Id, start));
                    }
                }
            }
        }
        return starts;

        bool IsPossible(DraftAssignment placed)
        {
            return request.From <= placed.Start && placed.End <= request.To && PlanOracle.IsAllowed(snapshot, placed, night.Assignments);
        }
    }
}