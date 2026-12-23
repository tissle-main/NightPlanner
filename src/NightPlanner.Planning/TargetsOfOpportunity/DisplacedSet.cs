using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.TargetsOfOpportunity;

internal sealed class DisplacedSet(NightConditions thisConditions, DependentAssignments thisDependents)
{
    private readonly Dictionary<int, int> causes = [];

    public long Cost { get; private set; }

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