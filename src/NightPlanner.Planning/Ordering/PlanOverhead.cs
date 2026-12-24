using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Ordering;

internal static class PlanOverhead
{
    public static int MinutesOn(int telescopeId, PlanState plan, RuleSet rules)
    {
        //Only the slewing and change-overs that the rules require. Waiting for the weather or a target is not an overhead.
        List<PlannedAssignment> ordered = plan.OnTelescope(telescopeId).OrderBy(a => a.Start).ToList();
        int minutes = 0;
        for(int i = 1; i < ordered.Count; i++)
        {
            minutes += rules.GapAfter(ordered[i - 1], ordered[i], plan.Conditions);
        }
        return minutes;
    }
    public static int MinutesOf(PlanState plan, RuleSet rules)
    {
        return plan.Conditions.Snapshot.Telescopes.Sum(t => MinutesOn(t.Id, plan, rules));
    }
}