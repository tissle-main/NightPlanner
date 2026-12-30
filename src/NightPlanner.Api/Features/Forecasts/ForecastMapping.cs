using NightPlanner.Planning;
using NightPlanner.Planning.Forecasting;

namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Converts forecasts to responses.</summary>
internal static class ForecastMapping
{
    /// <summary>Decimal places of values and percentages.</summary>
    private const int ValueDecimals = 2;

    /// <summary>Decimal places of shares.</summary>
    private const int ShareDecimals = 4;

    /// <summary>Rounds a number and leaves null as it is.</summary>
    /// <param name="value">Number to round; null when there is none.</param>
    /// <param name="decimals">Number of decimal places.</param>
    /// <returns>The rounded number, or null.</returns>
    private static decimal? Round(decimal? value, int decimals)
    {
        return value is decimal number ? decimal.Round(number, decimals) : null;
    }

    /// <summary>Converts an assignment.</summary>
    /// <param name="assignment">Assignment to convert.</param>
    /// <param name="published">Whether the assignment comes from a published plan.</param>
    /// <returns>The converted response.</returns>
    private static ForecastAssignmentResponse ToResponse(DraftAssignment assignment, bool published)
    {
        return new ForecastAssignmentResponse(
            ObId: assignment.BlockId,
            TelescopeId: assignment.TelescopeId,
            InstrumentId: assignment.InstrumentId,
            Start: assignment.Start,
            End: assignment.End,
            Published: published
        );
    }

    /// <summary>Converts a night; the published assignments come first.</summary>
    /// <param name="plan">Night of the forecast.</param>
    /// <returns>The converted response.</returns>
    private static ForecastNightResponse ToResponse(ForecastNightPlan plan)
    {
        IEnumerable<ForecastAssignmentResponse> published = (plan.Published ?? []).Select(a => ToResponse(a, published: true));
        IEnumerable<ForecastAssignmentResponse> assignments = published.Concat(plan.Added.Select(a => ToResponse(a, published: false)));
        return new ForecastNightResponse(
            SiteId: plan.SiteId,
            Date: plan.NightDate,
            HasPublishedPlan: plan.Published is not null,
            PlanValue: decimal.Round(plan.PlanValue, ValueDecimals),
            Assignments: assignments.OrderBy(a => a.Start).ThenBy(a => a.TelescopeId).ThenBy(a => a.ObId).ToList()
        );
    }

    /// <summary>Converts the totals of a program.</summary>
    /// <param name="program">Totals of the program.</param>
    /// <returns>The converted response.</returns>
    private static ForecastProgramResponse ToResponse(ProgramForecast program)
    {
        return new ForecastProgramResponse(
            ProgramId: program.ProgramId,
            PublishedMinutes: program.PublishedMinutes,
            PlannedMinutes: program.PlannedMinutes,
            PendingDemandMinutes: program.PendingDemandMinutes,
            CompletionPercent: Round(program.CompletionPercent, ValueDecimals),
            TargetShare: Round(program.TargetShare, ShareDecimals),
            ActualShare: Round(program.ActualShare, ShareDecimals)
        );
    }

    /// <summary>Converts the whole forecast to the result of the job.</summary>
    /// <param name="summary">Totals of the forecast.</param>
    /// <param name="payload">Parameters of the job.</param>
    /// <param name="nights">Simulated nights.</param>
    /// <returns>The result of the job.</returns>
    public static ForecastResult ToResult(this ForecastSummary summary, ForecastPayload payload, IReadOnlyList<ForecastNightPlan> nights)
    {
        return new ForecastResult(
            From: payload.From,
            To: payload.To,
            Fairness: payload.Fairness,
            Strategy: payload.Strategy,
            PlanValue: decimal.Round(summary.PlanValue, ValueDecimals),
            MaxShareDeviation: decimal.Round(summary.MaxShareDeviation, ShareDecimals),
            Programs: summary.Programs.Select(ToResponse).ToList(),
            AtRisk: summary.AtRisk.Select(
                r => new ForecastRiskResponse(r.BlockId, r.ProgramId, r.LatestStart, r.SeriesId, r.LastNight)
            ).ToList(),
            Nights: nights.Select(ToResponse).ToList()
        );
    }
}