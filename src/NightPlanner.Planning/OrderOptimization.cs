namespace NightPlanner.Planning;

public sealed record OrderOptimization(
    int OverheadMinutesBefore,
    int OverheadMinutesReordered,
    int OverheadMinutesAfter,
    decimal PlanValueBefore,
    decimal PlanValueAfter
);