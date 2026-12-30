namespace NightPlanner.Domain.Plans;

/// <summary>Stage in the life cycle of a plan.</summary>
public enum NightPlanStatus
{
    /// <summary>Proposal that reserves nothing.</summary>
    Draft,

    /// <summary>Plan in force; its blocks are scheduled.</summary>
    Published,

    /// <summary>Finished plan that no longer changes.</summary>
    Closed,
}