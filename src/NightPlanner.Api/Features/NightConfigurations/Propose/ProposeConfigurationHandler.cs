using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Consortium;

namespace NightPlanner.Api.Features.NightConfigurations.Propose;

/// <summary>Finds the most valuable configuration for the waiting blocks.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ProposeConfigurationHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    TimeProvider thisTimeProvider,
    ILogger<ProposeConfigurationHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the size, value and timing of a proposal.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="nightDate">Date of the night.</param>
    /// <param name="installations">Number of installed instruments.</param>
    /// <param name="value">Total value of the proposal.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Proposed {Installations} installations for the night of {NightDate}, value {Value}, {ElapsedMs} ms"
    )]
    private static partial void LogProposed(ILogger logger, DateOnly nightDate, int installations, decimal value, double elapsedMs);
    #endregion

    #region Instance
    /// <summary>Returns the proposal, or null when there is no such night.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The proposal, or null when there is no such night.</returns>
    /// <exception cref="DomainException">The night has already ended at every site.</exception>
    public async Task<ConfigurationProposalResponse?> HandleAsync(DateOnly date, CancellationToken cancellationToken)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        long started = thisTimeProvider.GetTimestamp();
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        List<Night> requested = await thisDb.Nights.AsNoTracking().Where(n => n.Date == date).OrderBy(n => n.SiteId).ToListAsync(cancellationToken);
        if(requested.Count == 0)
        {
            return null;
        }
        List<Night> nights = requested.Where(n => n.End > now).ToList();
        if(nights.Count == 0)
        {
            throw new DomainException(ErrorCodes.NightEnded, "The night has already ended at every site.", DomainErrorKind.Conflict);
        }
        int[] siteIds = nights.Select(n => n.SiteId).ToArray();
        IQueryable<Telescope> onSites = thisDb.Telescopes.AsNoTracking().Where(t => siteIds.Contains(t.SiteId));
        List<Telescope> telescopes = await onSites.OrderBy(t => t.Id).ToListAsync(cancellationToken);
        IQueryable<Instrument> ofSites = thisDb.Instruments.AsNoTracking().Where(i => siteIds.Contains(i.SiteId));
        List<Instrument> instruments = await ofSites.OrderBy(i => i.Id).ToListAsync(cancellationToken);
        List<SiteSnapshot> sites = await thisLoader.LoadConfigurationsAsync(nights, telescopes, instruments, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        IReadOnlyList<ConfigurationPair> chosen = ExactConfiguration.Choose(
            telescopes: telescopes.Select(t => new TelescopePorts(t.Id, t.Ports)).ToList(),
            pairs: sites.SelectMany(s => ConfigurationDemand.Of(s.Snapshot, cancellationToken)).ToList()
        );
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);
        decimal value = chosen.Sum(p => p.Value);
        LogProposed(thisLogger, date, chosen.Count, value, elapsed.TotalMilliseconds);
        Dictionary<int, int> siteOf = telescopes.ToDictionary(t => t.Id, t => t.SiteId);
        return new ConfigurationProposalResponse(
            Night: date,
            TotalValue: decimal.Round(value, 2),
            ElapsedMs: (long)elapsed.TotalMilliseconds,
            Sites: siteIds.Select(id => new SiteProposalResponse(id, InstalledAt(id))).ToList()
        );

        List<ProposedInstallationResponse> InstalledAt(int siteId)
        {
            return chosen.Where(p => siteOf[p.TelescopeId] == siteId).Select(
                p => new ProposedInstallationResponse(p.TelescopeId, p.InstrumentId, decimal.Round(p.Value, 2))
            ).ToList();
        }
    }
    #endregion
}