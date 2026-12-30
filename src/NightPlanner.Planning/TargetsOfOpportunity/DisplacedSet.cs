using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Set of displaced assignments that keeps its total cost up to date.</summary>
/// <param name="thisConditions">Conditions of the night.</param>
/// <param name="thisDependents">Finds the dependents of the assignments.</param>
internal sealed class DisplacedSet(NightConditions thisConditions, DependentAssignments thisDependents)
{
    /// <summary>For each displaced block, the number of assignments because of which it is displaced.</summary>
    private readonly Dictionary<int, int> causes = [];

    /// <summary>Total value of the displaced blocks, in score-minutes.</summary>
    public long Cost { get; private set; }

    /// <summary>Adds an assignment and everything that depends on it.</summary>
    /// <param name="assignment">Assignment that gets in the way.</param>
    public void Add(PlannedAssignment assignment)
    {
        foreach(PlannedAssignment displaced in thisDependents.With(assignment))
        {
            //A block can depend on several displaced ones, but its value is lost only once.
            int count = this.causes.GetValueOrDefault(displaced.Block.Id);
            this.causes[displaced.Block.Id] = count + 1;
            if(count == 0)
            {
                Cost += thisConditions.ValueOf(displaced.Block);
            }
        }
    }

    /// <summary>Removes an assignment and those dependents that nothing else displaces.</summary>
    /// <param name="assignment">Assignment that is no longer in the way.</param>
    public void Remove(PlannedAssignment assignment)
    {
        foreach(PlannedAssignment displaced in thisDependents.With(assignment))
        {
            int count = this.causes[displaced.Block.Id] - 1;
            this.causes[displaced.Block.Id] = count;
            if(count == 0)
            {
                Cost -= thisConditions.ValueOf(displaced.Block);
            }
        }
    }
}