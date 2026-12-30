using NightPlanner.Planning.Dependencies;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Finds the assignments that have to leave the plan together.</summary>
internal sealed class DependentAssignments
{
    /// <summary>Assignments that can be displaced, by block.</summary>
    private readonly IReadOnlyDictionary<int, PlannedAssignment> movable;

    /// <summary>Direct dependents among them, by predecessor.</summary>
    private readonly ILookup<int, int> direct;

    /// <summary>Results that have already been found.</summary>
    private readonly Dictionary<int, IReadOnlyList<PlannedAssignment>> closures = [];

    /// <summary>Prepares the dependencies between the movable assignments.</summary>
    /// <param name="movable">Assignments that can be displaced, by block.</param>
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

    /// <summary>Finds the assignment with all its dependents.</summary>
    /// <param name="assignment">Assignment to look at.</param>
    /// <returns>The assignment with all its dependents.</returns>
    private List<PlannedAssignment> Collect(PlannedAssignment assignment)
    {
        IReadOnlyList<int> dependents = DependentSearch.Find(assignment.Block.Id, id => this.direct[id]);
        return [assignment, ..dependents.Select(id => this.movable[id])];
    }

    /// <summary>Returns the assignment together with everything that directly or indirectly depends on it.</summary>
    /// <param name="assignment">Assignment to look at.</param>
    /// <returns>The assignment together with everything that directly or indirectly depends on it.</returns>
    public IReadOnlyList<PlannedAssignment> With(PlannedAssignment assignment)
    {
        //Without the assignment everything that depends on it, directly or not, would lose its predecessor.
        if(!this.closures.TryGetValue(assignment.Block.Id, out IReadOnlyList<PlannedAssignment>? closure))
        {
            closure = Collect(assignment);
            this.closures.Add(assignment.Block.Id, closure);
        }
        return closure;
    }
}