using NightPlanner.Planning;
using NightPlanner.Planning.Forecasting;

namespace NightPlanner.Api.Features.Forecasts;

internal static class ForecastMapping
{
    private const int ValueDecimals = 2;
    private const int ShareDecimals = 4;

    private static decimal? Round(decimal? value, int decimals)
    {
        return value is decimal number ? decimal.Round(number, decimals) : null;
    }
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