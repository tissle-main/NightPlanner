using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

/// <summary>Effect of the order optimization in a response.</summary>
/// <param name="OverheadMinutesBefore">Overhead before the optimization, in minutes.</param>
/// <param name="OverheadMinutesReordered">Overhead of the same blocks in the new order, in minutes.</param>
/// <param name="OverheadMinutesAfter">Overhead after the freed time was filled, in minutes.</param>
/// <param name="PlanValueBefore">Value of the plan before the optimization.</param>
/// <param name="PlanValueAfter">Value of the plan after the optimization.</param>
internal sealed record OrderOptimizationResponse(
    int OverheadMinutesBefore,
    int OverheadMinutesReordered,
    int OverheadMinutesAfter,
    decimal PlanValueBefore,
    decimal PlanValueAfter
)
{
    #region Static
    /// <summary>Converts the effect to a response; returns null when there is none.</summary>
    /// <param name="optimization">Effect of the order optimization; null when it was not requested.</param>
    /// <returns>The response, or null when the order was not optimized.</returns>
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