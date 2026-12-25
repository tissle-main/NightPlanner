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

internal sealed partial class ProposeConfigurationHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    TimeProvider thisTimeProvider,
    ILogger<ProposeConfigurationHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Proposed {Installations} installations for the night of {NightDate}, value {Value}, {ElapsedMs} ms"
    )]
    private static partial void LogProposed(ILogger logger, DateOnly nightDate, int installations, decimal value, double elapsedMs);
    #endregion

    #region Instance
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