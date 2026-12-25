using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.NightConfigurations.Change;

internal sealed partial class ChangeConfigurationHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    TimeProvider thisTimeProvider,
    ILogger<ChangeConfigurationHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(Level = LogLevel.Information, Message = "Changed the configuration of night {NightId}: {Installations} instruments installed")]
    private static partial void LogChanged(ILogger logger, int nightId, int installations);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The configuration of night {NightId} was not changed: {Violations} assignments use removed instruments"
    )]
    private static partial void LogRejected(ILogger logger, int nightId, int violations);

    private static List<RequestError> FindUnknown(
        IReadOnlyList<RequestedInstallation> requested,
        Dictionary<int, Telescope> telescopes,
        Dictionary<int, Instrument> instruments
    )
    {
        List<RequestError> unknown = [];
        foreach((int index, RequestedInstallation installation) in requested.Index())
        {
            if(!telescopes.ContainsKey(installation.TelescopeId!.Value))
            {
                unknown.Add(new RequestError(
                    Path: FormattableString.Invariant($"installations[{index}].telescopeId"),
                    Code: TelescopesEndpoints.TelescopeNotFoundCode,
                    Message: FormattableString.Invariant($"Telescope {installation.TelescopeId} was not found.")
                ));
            }
            if(!instruments.ContainsKey(installation.InstrumentId!.Value))
            {
                unknown.Add(new RequestError(
                    Path: FormattableString.Invariant($"installations[{index}].instrumentId"),
                    Code: InstrumentsEndpoints.InstrumentNotFoundCode,
                    Message: FormattableString.Invariant($"Instrument {installation.InstrumentId} was not found.")
                ));
            }
        }
        return unknown;
    }
    #endregion

    #region Instance
    private async Task<IReadOnlyList<RuleViolation>> CheckPublishedAsync(Night night, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IQueryable<NightPlan> published = thisDb.NightPlans.AsNoTracking().Where(
            p => p.NightId == night.Id && p.Status == NightPlanStatus.Published
        );
        if(await published.SingleOrDefaultAsync(cancellationToken) is not NightPlan plan)
        {
            return [];
        }
        Site site = await thisDb.Sites.AsNoTracking().SingleAsync(s => s.Id == night.SiteId, cancellationToken);
        int[] blockIds = plan.Assignments.Select(a => a.ObservationBlockId).ToArray();
        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(site, night, blockIds, now, cancellationToken);
        return NightPlanChecker.CheckConfiguration(snapshot, plan.ToChecked());
    }
    public async Task<ConfigurationOutcome> HandleAsync(
        int siteId,
        DateOnly date,
        IReadOnlyList<RequestedInstallation> requested,
        CancellationToken cancellationToken
    )
    {
        //Under the lock of the night, like every change of its published plan: neither can miss the other.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        IQueryable<int?> nightIds = thisDb.Nights.Where(n => n.SiteId == siteId && n.Date == date).Select(n => (int?)n.Id);
        if(await nightIds.SingleOrDefaultAsync(cancellationToken) is not int nightId)
        {
            return ConfigurationOutcome.NotFound;
        }
        await thisDb.LockNightAsync(nightId, cancellationToken);
        Night night = await thisDb.Nights.SingleAsync(n => n.Id == nightId, cancellationToken);
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        night.RequireNotEnded(now);

        int[] telescopeIds = requested.Select(i => i.TelescopeId!.Value).ToArray();
        int[] instrumentIds = requested.Select(i => i.InstrumentId!.Value).ToArray();
        IQueryable<Telescope> namedTelescopes = thisDb.Telescopes.AsNoTracking().Where(t => telescopeIds.Contains(t.Id));
        Dictionary<int, Telescope> telescopes = await namedTelescopes.ToDictionaryAsync(t => t.Id, cancellationToken);
        IQueryable<Instrument> namedInstruments = thisDb.Instruments.AsNoTracking().Where(i => instrumentIds.Contains(i.Id));
        Dictionary<int, Instrument> instruments = await namedInstruments.ToDictionaryAsync(i => i.Id, cancellationToken);
        List<RequestError> unknown = FindUnknown(requested, telescopes, instruments);
        if(unknown.Count > 0)
        {
            return ConfigurationOutcome.Invalid(unknown);
        }

        night.Reconfigure(requested.Select(i => (instruments[i.InstrumentId!.Value], telescopes[i.TelescopeId!.Value])).ToList());
        IReadOnlyList<RuleViolation> violations = await CheckPublishedAsync(night, now, cancellationToken);
        if(violations.Count > 0)
        {
            LogRejected(thisLogger, nightId, violations.Count);
            return ConfigurationOutcome.Violated(violations);
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogChanged(thisLogger, nightId, night.Installations.Count);
        return ConfigurationOutcome.Changed(NightConfigurationResponse.From(night));
    }
    #endregion
}