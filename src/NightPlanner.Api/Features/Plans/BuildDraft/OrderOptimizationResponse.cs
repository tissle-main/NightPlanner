using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

internal sealed record OrderOptimizationResponse(
    int OverheadMinutesBefore,
    int OverheadMinutesReordered,
    int OverheadMinutesAfter,
    decimal PlanValueBefore,
    decimal PlanValueAfter
)
{
    #region Static
    public static OrderOptimizationResponse? From(OrderOptimization? optimization)
    {
        if(optimization is null)
        {
            return null;
        }
        return new OrderOptimizationResponse(
            OverheadMinutesBefore: optimization.OverheadMinutesBefore,
            OverheadMinutesReordered: optimization.OverheadMinutesReordered,
            OverheadMinutesAfter: optimization.OverheadMinutesAfter,
            PlanValueBefore: decimal.Round(optimization.PlanValueBefore, 2),
            PlanValueAfter: decimal.Round(optimization.PlanValueAfter, 2)
        );
    }
    #endregion
}