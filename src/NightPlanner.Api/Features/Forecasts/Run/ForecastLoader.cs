using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using NightPlanner.Planning.Forecasting;

namespace NightPlanner.Api.Features.Forecasts.Run;

/// <summary>Loads everything a forecast needs.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisSnapshots">Loader of the planning data.</param>
internal sealed class ForecastLoader(AppDbContext thisDb, PlanningSnapshotLoader thisSnapshots)
{
    /// <summary>Loads the assignments of the published plans by night.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The assignments of the published plans by night.</returns>
    private async Task<IReadOnlyDictionary<int, IReadOnlyList<DraftAssignment>>> LoadPublishedAsync(
        List<Night> nights,
        CancellationToken cancellationToken
    )
    {
        int[] nightIds = nights.Select(n => n.Id).ToArray();
        IQueryable<NightPlan> published = thisDb.NightPlans.AsNoTracking().Where(
            p => p.Status == NightPlanStatus.Published && nightIds.Contains(p.NightId)
        );
        List<NightPlan> plans = await published.ToListAsync(cancellationToken);
        return plans.ToDictionary(p => p.NightId, p => p.ToChecked());
    }

    /// <summary>Loads the series with the number of missed instances.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The series with the number of missed instances.</returns>
    private async Task<List<ForecastSeries>> LoadSeriesAsync(CancellationToken cancellationToken)
    {
        IQueryable<ForecastSeries> series = thisDb.CadenceSeries.OrderBy(s => s.Id).Select(
            s => new ForecastSeries(
                Id: s.Id,
                InstanceCount: s.InstanceCount,
                MissedCount: thisDb.ObservationBlocks.Count(o => o.SeriesId == s.Id && o.Status == ObservationBlockStatus.Missed)
            )
        );
        return await series.ToListAsync(cancellationToken);
    }

    /// <summary>Loads the data of the horizon in one consistent state.</summary>
    /// <param name="payload">Parameters of the job.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Everything the forecast needs.</returns>
    public async Task<ForecastInput> LoadAsync(ForecastPayload payload, DateTimeOffset now, CancellationToken cancellationToken)
    {
        //Several queries have to see the same state, and nothing is read from the database after them.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(
            isolationLevel: IsolationLevel.RepeatableRead,
            cancellationToken: cancellationToken
        );
        IQueryable<Night> horizon = thisDb.Nights.AsNoTracking().Where(n => n.Date >= payload.From && n.Date <= payload.To && n.End > now);
        List<Night> nights = await horizon.OrderBy(n => n.Id).ToListAsync(cancellationToken);
        List<ForecastNight> snapshots = [];
        if(nights.Count > 0)
        {
            snapshots = await thisSnapshots.LoadHorizonAsync(nights, await LoadPublishedAsync(nights, cancellationToken), now, cancellationToken);
        }
        IQueryable<ForecastProgram> programs = thisDb.Programs.OrderBy(p => p.Id).Select(p => new ForecastProgram(p.Id, p.AllocatedMinutes));
        ForecastInput input = new(
            From: payload.From,
            To: payload.To,
            Now: now,
            Fairness: payload.Fairness,
            Strategy: payload.Strategy,
            Nights: snapshots,
            Programs: await programs.ToListAsync(cancellationToken),
            Series: await LoadSeriesAsync(cancellationToken)
        );
        await transaction.CommitAsync(cancellationToken);
        return input;
    }
}