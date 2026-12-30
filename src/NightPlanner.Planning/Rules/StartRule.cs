using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Base of the rules that judge an assignment by its own start.</summary>
internal abstract class StartRule : IPlanningRule
{
    #region Instance
    /// <summary>Explains the violation for the user.</summary>
    /// <param name="assignment">Assignment that breaks the rule.</param>
    /// <returns>Text of the explanation.</returns>
    protected abstract string Describe(PlannedAssignment assignment);
    #endregion

    #region IPlanningRule
    /// <inheritdoc />
    public abstract string Code { get; }

    /// <inheritdoc />
    public abstract string? UnscheduledReason { get; }

    /// <inheritdoc />
    public abstract bool DependsOnPlan { get; }

    /// <inheritdoc />
    public abstract bool AppliesToTargetOfOpportunity { get; }

    /// <inheritdoc />
    public abstract StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts);

    /// <inheritdoc />
    public virtual IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan)
    {
        //The same condition as in the search: the start of the assignment has to survive the restriction.
        StartWindows start = StartWindows.Of([new StartRange(assignment.Start, assignment.Start)]);
        if(Restrict(assignment.Block, assignment.Slot, plan, start).IsEmpty)
        {
            yield return new RuleViolation(Code, assignment.Block.Id, ConflictsWith: null, Describe(assignment));
        }
    }
    #endregion
}