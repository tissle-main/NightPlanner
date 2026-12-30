using System.Globalization;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires the whole observation to be within the night.</summary>
internal sealed class NightBoundsRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => "I1";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.NotVisible;
    }

    /// <inheritdoc />
    public override bool DependsOnPlan
    {
        get => false;
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return "The assignment is not inside the night.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        return starts.Within(0, plan.Conditions.NightMinutes - block.DurationMinutes);
    }

    /// <inheritdoc />
    public override IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan)
    {
        int planned = assignment.End - assignment.Start;
        if(planned != assignment.Block.DurationMinutes)
        {
            string message = string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"The assignment lasts {planned} minutes instead of {assignment.Block.DurationMinutes}."
            );
            return [new RuleViolation(Code, assignment.Block.Id, ConflictsWith: null, message)];
        }
        return base.Check(assignment, plan);
    }
    #endregion
}