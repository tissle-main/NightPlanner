using NightPlanner.Domain.Common;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires an instrument that is installed on the telescope and has all the required capabilities.</summary>
internal sealed class InstalledInstrumentRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => RuleCodes.InstalledInstrument;
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => null;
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
        return $"Instrument {assignment.Slot.InstrumentId} is not installed on telescope {assignment.Slot.TelescopeId} "
            + "this night or does not cover the requirements.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        PlanningInstrument? instrument = plan.Conditions.FindInstalled(slot);
        bool suitable = instrument is not null && Capabilities.Covers(instrument.Capabilities, block.RequiredCapabilities);
        return suitable ? starts : StartWindows.None;
    }
    #endregion
}