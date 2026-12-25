using NightPlanner.Domain.Common;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class InstalledInstrumentRule : StartRule
{
    #region Base
    public override string Code
    {
        get => RuleCodes.InstalledInstrument;
    }
    public override string? UnscheduledReason
    {
        get => null;
    }
    public override bool DependsOnPlan
    {
        get => false;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return $"Instrument {assignment.Slot.InstrumentId} is not installed on telescope {assignment.Slot.TelescopeId} "
            + "this night or does not cover the requirements.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        PlanningInstrument? instrument = plan.Conditions.FindInstalled(slot);
        bool suitable = instrument is not null && Capabilities.Covers(instrument.Capabilities, block.RequiredCapabilities);
        return suitable ? starts : StartWindows.None;
    }
    #endregion
}