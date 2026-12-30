using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Moon;

namespace NightPlanner.Api.Features.MoonData;

/// <summary>Stores data about the Moon.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class SubmitMoonDataHandler(AppDbContext thisDb, ILogger<SubmitMoonDataHandler> thisLogger)
{
    #region Static
    /// <summary>Logs the number of stored hours.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="added">Number of added items.</param>
    /// <param name="replaced">Number of hours whose data was replaced.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Stored data about the Moon for site {SiteId}: {Added} hours added, {Replaced} replaced")]
    private static partial void LogStored(ILogger logger, int siteId, int added, int replaced);
    #endregion

    #region Instance
    /// <summary>Adds new hours and replaces the known ones.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="hours">Data by hour.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The numbers of added and replaced hours.</returns>
    public async Task<MoonDataResponse> HandleAsync(int siteId, IReadOnlyList<MoonHour> hours, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        await thisDb.LockSiteAsync(siteId, cancellationToken);
        DateTimeOffset[] starts = hours.Select(h => h.Start).ToArray();
        IQueryable<MoonHour> known = thisDb.MoonHours.Where(m => m.SiteId == siteId && starts.Contains(m.Start));
        Dictionary<DateTimeOffset, MoonHour> stored = await known.ToDictionaryAsync(m => m.Start, cancellationToken);
        foreach(MoonHour hour in hours)
        {
            if(stored.TryGetValue(hour.Start, out MoonHour? previous))
            {
                previous.Replace(hour);
            }
            else
            {
                thisDb.MoonHours.Add(hour);
            }
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        MoonDataResponse response = new(siteId, Added: hours.Count - stored.Count, Replaced: stored.Count);
        LogStored(thisLogger, siteId, response.Added, response.Replaced);
        return response;
    }
    #endregion
}