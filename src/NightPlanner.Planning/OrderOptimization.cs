namespace NightPlanner.Planning;

/// <summary>Effect of optimizing the order of observations.</summary>
/// <param name="OverheadMinutesBefore">Overhead before the optimization, in minutes.</param>
/// <param name="OverheadMinutesReordered">Overhead of the same blocks in the new order, in minutes.</param>
/// <param name="OverheadMinutesAfter">Overhead after the freed time was filled, in minutes.</param>
/// <param name="PlanValueBefore">Value of the plan before the optimization.</param>
/// <param name="PlanValueAfter">Value of the plan after the optimization.</param>
/// <remarks>The overhead is the time spent on slewing and changing instruments.</remarks>
public sealed record OrderOptimization(
    int OverheadMinutesBefore,
    int OverheadMinutesReordered,
    int OverheadMinutesAfter,
    decimal PlanValueBefore,
    decimal PlanValueAfter
);