namespace NightPlanner.Api.Features.Plans.BuildDraft;

internal sealed record OrderOptimizationResponse(
    int OverheadMinutesBefore,
    int OverheadMinutesReordered,
    int OverheadMinutesAfter,
    decimal PlanValueBefore,
    decimal PlanValueAfter
);