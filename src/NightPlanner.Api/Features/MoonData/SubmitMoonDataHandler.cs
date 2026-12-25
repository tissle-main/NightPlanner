using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Moon;

namespace NightPlanner.Api.Features.MoonData;

internal sealed partial class SubmitMoonDataHandler(AppDbContext thisDb, ILogger<SubmitMoonDataHandler> thisLogger)
{
    #region Static
    [LoggerMessage(Level = LogLevel.Information, Message = "Stored data about the Moon for site {SiteId}: {Added} hours added, {Replaced} replaced")]
    private static partial void LogStored(ILogger logger, int siteId, int added, int replaced);
    #endregion

    #region Instance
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