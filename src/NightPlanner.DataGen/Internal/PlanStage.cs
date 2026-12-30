namespace NightPlanner.DataGen.Internal;

/// <summary>What happens with the plan of a generated night.</summary>
internal enum PlanStage
{
    /// <summary>The night has no plan.</summary>
    Unplanned,

    /// <summary>The night is over and its plan is closed.</summary>
    Completed,

    /// <summary>The night has a published plan.</summary>
    Published,
}