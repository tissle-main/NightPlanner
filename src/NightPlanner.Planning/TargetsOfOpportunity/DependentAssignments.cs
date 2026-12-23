using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

internal sealed class DependentAssignments
{
    private readonly ILookup<int, PlannedAssignment> direct;
    private readonly Dictionary<int, IReadOnlyList<PlannedAssignment>> closures = [];

    public DependentAssignments(IEnumerable<PlannedAssignment> movable)
    {
        IEnumerable<(int PredecessorId, PlannedAssignment Dependent)> edges = movable.SelectMany(
            collectionSelector: a => a.Block.Dependencies,
            resultSelector: static (int PredecessorId, PlannedAssignment Dependent)(PlannedAssignment a, PlanningDependency d) =>
            {
                return (d.PredecessorId, a);
            }
        );
        this.direct = edges.ToLookup(e => e.PredecessorId, e => e.Dependent);
    }

    private List<PlannedAssignment> Collect(PlannedAssignment assignment)
    {
        List<PlannedAssignment> found = [assignment];
        HashSet<int> visited = [assignment.Block.Id];
        for(int i = 0; i < found.Count; i++)
        {
            found.AddRange(this.direct[found[i].Block.Id].Where(d => visited.Add(d.Block.Id)));
        }
        return found;
    }
    public IReadOnlyList<PlannedAssignment> With(PlannedAssignment assignment)
    {
        //The assignment itself and everything that depends on it, directly or not: without it they would violate rule I8.
        if(!this.closures.TryGetValue(assignment.Block.Id, out IReadOnlyList<PlannedAssignment>? closure))
        {
            closure = Collect(assignment);
            this.closures.Add(assignment.Block.Id, closure);
        }
        return closure;
    }
}