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

/// <summary>Changes the installed instruments of a night if its published plan stays valid.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ChangeConfigurationHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    TimeProvider thisTimeProvider,
    ILogger<ChangeConfigurationHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs a changed configuration.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="installations">Number of installed instruments.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Changed the configuration of night {NightId}: {Installations} instruments installed")]
    private static partial void LogChanged(ILogger logger, int nightId, int installations);

    /// <summary>Logs a configuration rejected because of the published plan.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="violations">Number of broken rules.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The configuration of night {NightId} was not changed: {Violations} assignments use removed instruments"
    )]
    private static partial void LogRejected(ILogger logger, int nightId, int violations);

    /// <summary>Returns an error for every telescope and instrument that does not exist.</summary>
    /// <param name="requested">All the installations of the new configuration.</param>
    /// <param name="telescopes">Existing telescopes by identifier.</param>
    /// <param name="instruments">Existing instruments by identifier.</param>
    /// <returns>An error for every telescope and instrument that does not exist.</returns>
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
    /// <summary>Returns the assignments of the published plan that would lose their instrument.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The assignments of the published plan that would lose their instrument.</returns>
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

    /// <summary>Replaces the configuration or returns the reasons why it cannot be replaced.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="date">Date of the night.</param>
    /// <param name="requested">All the installations of the new configuration.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The new configuration, or the reasons why it cannot be used.</returns>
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