using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Tests.Fakes;

internal sealed class ExhaustiveOrder(PlanState thisPlan)
{
    #region Static
    public static int FindSmallestOverhead(PlanState plan, int telescopeId)
    {
        //Tries every order of the assignments of one telescope. The other telescopes keep their assignments, the plan is restored.
        List<PlannedAssignment> assignments = plan.OnTelescope(telescopeId).ToList();
        assignments.ForEach(a => plan.Remove(a.Block.Id));
        ExhaustiveOrder search = new(plan);
        search.Continue(assignments, previous: null, overhead: 0);
        assignments.ForEach(plan.Add);
        return search.smallest;
    }
    #endregion

    #region Instance
    private int smallest = int.MaxValue;

    private void Continue(List<PlannedAssignment> remaining, PlannedAssignment? previous, int overhead)
    {
        if(overhead >= this.smallest)
        {
            return;
        }
        if(remaining.Count == 0)
        {
            //The rest of the plan can depend on the moved blocks.
            this.smallest = RuleSet.Standard.Check(thisPlan).Count == 0 ? overhead : this.smallest;
            return;
        }
        foreach(PlannedAssignment next in remaining)
        {
            StartWindows possible = RuleSet.Standard.RestrictByConditions(next.Block, next.Slot, thisPlan);
            StartWindows after = possible.Within(previous?.End ?? int.MinValue, int.MaxValue);
            StartWindows starts = RuleSet.Standard.RestrictByPlan(next.Block, next.Slot, thisPlan, after);
            if(starts.IsEmpty)
            {
                continue;
            }
            PlannedAssignment placed = Nights.Assignment(next.Block, starts.Earliest, next.Slot);
            int gap = previous is null ? 0 : RuleSet.Standard.GapAfter(previous, placed, thisPlan.Conditions);
            thisPlan.Add(placed);
            Continue(remaining.Where(r => r != next).ToList(), placed, overhead + gap);
            thisPlan.Remove(next.Block.Id);
        }
    }
    #endregion
}