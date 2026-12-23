using NightPlanner.Planning.Dependencies;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

internal sealed class DependentAssignments
{
    private readonly IReadOnlyDictionary<int, PlannedAssignment> movable;
    private readonly ILookup<int, int> direct;
    private readonly Dictionary<int, IReadOnlyList<PlannedAssignment>> closures = [];

    public DependentAssignments(IReadOnlyDictionary<int, PlannedAssignment> movable)
    {
        this.movable = movable;
        IEnumerable<(int PredecessorId, int DependentId)> edges = movable.Values.SelectMany(
            collectionSelector: a => a.Block.Dependencies,
            resultSelector: static (int PredecessorId, int DependentId)(PlannedAssignment a, PlanningDependency d) =>
            {
                return (d.PredecessorId, a.Block.Id);
            }
        );
        this.direct = edges.ToLookup(e => e.PredecessorId, e => e.DependentId);
    }

    private List<PlannedAssignment> Collect(PlannedAssignment assignment)
    {
        IReadOnlyList<int> dependents = DependentSearch.Find(assignment.Block.Id, id => this.direct[id]);
        return [assignment, ..dependents.Select(id => this.movable[id])];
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