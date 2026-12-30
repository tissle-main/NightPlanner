using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Ordering;

/// <summary>Counts the time a plan spends on preparing telescopes.</summary>
internal static class PlanOverhead
{
    /// <summary>Returns the overhead of one telescope, in minutes.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="rules">Rules of planning.</param>
    /// <returns>The overhead of one telescope, in minutes.</returns>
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

    /// <summary>Returns the overhead of the whole plan, in minutes.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="rules">Rules of planning.</param>
    /// <returns>The overhead of the whole plan, in minutes.</returns>
    public static int MinutesOf(PlanState plan, RuleSet rules)
    {
        return plan.Conditions.Snapshot.Telescopes.Sum(t => MinutesOn(t.Id, plan, rules));
    }
}