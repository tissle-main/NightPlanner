using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.DataGen;
using NightPlanner.Domain.Targets;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Seeding;

internal sealed class DataSetWriter(AppDbContext thisDb)
{
    #region Static
    private const string TruncateSql = "TRUNCATE sites, targets, programs, idempotency_records, background_jobs RESTART IDENTITY CASCADE";
    private const string SynchronizeSequencesSql = """
        SELECT setval(pg_get_serial_sequence('sites', 'id'), (SELECT max(id) FROM sites));
        SELECT setval(pg_get_serial_sequence('telescopes', 'id'), (SELECT max(id) FROM telescopes));
        SELECT setval(pg_get_serial_sequence('instruments', 'id'), (SELECT max(id) FROM instruments));
        SELECT setval(pg_get_serial_sequence('targets', 'id'), (SELECT max(id) FROM targets));
        SELECT setval(pg_get_serial_sequence('programs', 'id'), (SELECT max(id) FROM programs));
        SELECT setval(pg_get_serial_sequence('nights', 'id'), (SELECT max(id) FROM nights));
        SELECT setval(pg_get_serial_sequence('cadence_series', 'id'), (SELECT max(id) FROM cadence_series));
        SELECT setval(pg_get_serial_sequence('observation_blocks', 'id'), (SELECT max(id) FROM observation_blocks));
        """;
    private const string CopyVisibilityWindowsSql = "COPY visibility_windows (target_id, night_id, start, \"end\") FROM STDIN (FORMAT BINARY)";
    private static readonly TimeSpan CopyTimeout = TimeSpan.FromMinutes(10);
    #endregion

    #region Instance
    private async Task<bool> HasDataAsync(CancellationToken cancellationToken)
    {
        bool hasCatalog = await thisDb.Sites.AnyAsync(cancellationToken) || await thisDb.Targets.AnyAsync(cancellationToken);
        return hasCatalog || await thisDb.Programs.AnyAsync(cancellationToken);
    }
    private async Task CopyVisibilityWindowsAsync(IReadOnlyList<VisibilityWindow> windows, CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = (NpgsqlConnection)thisDb.Database.GetDbConnection();
        await using NpgsqlBinaryImporter importer = await connection.BeginBinaryImportAsync(CopyVisibilityWindowsSql, cancellationToken);

        //The foreign keys of all the rows are checked when the copy ends. On a busy machine that takes longer than the default 30 seconds.
        importer.Timeout = CopyTimeout;
        foreach(VisibilityWindow window in windows)
        {
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(window.TargetId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(window.NightId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(window.Start, NpgsqlDbType.TimestampTz, cancellationToken);
            await importer.WriteAsync(window.End, NpgsqlDbType.TimestampTz, cancellationToken);
        }
        await importer.CompleteAsync(cancellationToken);
    }
    public async Task<bool> WriteAsync(DataSet data, bool reset, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        if(reset)
        {
            await thisDb.Database.ExecuteSqlRawAsync(TruncateSql, cancellationToken);
        }
        else if(await HasDataAsync(cancellationToken))
        {
            return false;
        }
        thisDb.Sites.AddRange(data.Sites);
        thisDb.Telescopes.AddRange(data.Telescopes);
        thisDb.Instruments.AddRange(data.Instruments);
        thisDb.Targets.AddRange(data.Targets);
        thisDb.Programs.AddRange(data.Programs);
        thisDb.Nights.AddRange(data.Nights);
        thisDb.WeatherForecastHours.AddRange(data.WeatherForecastHours);
        thisDb.MoonHours.AddRange(data.MoonHours);
        thisDb.MaintenanceWindows.AddRange(data.MaintenanceWindows);
        thisDb.CadenceSeries.AddRange(data.Series);
        thisDb.ObservationBlocks.AddRange(data.ObservationBlocks);
        thisDb.NightPlans.AddRange(data.Plans);
        thisDb.PlanVersions.AddRange(data.PlanVersions);
        await thisDb.SaveChangesAsync(cancellationToken);
        await CopyVisibilityWindowsAsync(data.VisibilityWindows, cancellationToken);
        await thisDb.Database.ExecuteSqlRawAsync(SynchronizeSequencesSql, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
    #endregion
}