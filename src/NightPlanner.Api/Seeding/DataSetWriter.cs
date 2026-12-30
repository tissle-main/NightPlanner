using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.DataGen;
using NightPlanner.Domain.Targets;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Seeding;

/// <summary>Saves generated data to the database.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class DataSetWriter(AppDbContext thisDb)
{
    #region Static
    /// <summary>Deletes all the data.</summary>
    private const string TruncateSql = "TRUNCATE sites, targets, programs, idempotency_records, background_jobs RESTART IDENTITY CASCADE";

    /// <summary>Moves the identifier sequences past the inserted rows.</summary>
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

    /// <summary>Command for the bulk insert of visibility windows.</summary>
    private const string CopyVisibilityWindowsSql = "COPY visibility_windows (target_id, night_id, start, \"end\") FROM STDIN (FORMAT BINARY)";

    /// <summary>Time allowed for the bulk insert.</summary>
    private static readonly TimeSpan CopyTimeout = TimeSpan.FromMinutes(10);
    #endregion

    #region Instance
    /// <summary>Tells whether the database already has data.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the database already has data; otherwise, <c>false</c>.</returns>
    private async Task<bool> HasDataAsync(CancellationToken cancellationToken)
    {
        bool hasCatalog = await thisDb.Sites.AnyAsync(cancellationToken) || await thisDb.Targets.AnyAsync(cancellationToken);
        return hasCatalog || await thisDb.Programs.AnyAsync(cancellationToken);
    }

    /// <summary>Saves the visibility windows in bulk.</summary>
    /// <param name="windows">Visibility windows to save.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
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

    /// <summary>Saves the data in one transaction; returns false when the database is not empty and must not be reset.</summary>
    /// <param name="data">Data to save.</param>
    /// <param name="reset">Whether to delete the existing data first.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the data was saved; <c>false</c> if the database is not empty and must not be reset.</returns>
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