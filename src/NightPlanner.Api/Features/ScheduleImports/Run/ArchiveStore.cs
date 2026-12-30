using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Archive;
using NightPlanner.Planning.ScheduleImports;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Features.ScheduleImports.Run;

/// <summary>Reads and writes the archive of past observations.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class ArchiveStore(AppDbContext thisDb)
{
    #region Static
    /// <summary>Command for the bulk insert.</summary>
    private const string CopySql = """
        COPY archived_assignments (observation_block_id, telescope_id, instrument_id, start, "end") FROM STDIN (FORMAT BINARY)
        """;

    /// <summary>Time allowed for the bulk insert.</summary>
    private static readonly TimeSpan CopyTimeout = TimeSpan.FromMinutes(5);
    #endregion

    #region Instance
    /// <summary>Returns the observations that overlap the period.</summary>
    /// <param name="start">Start of the period, UTC.</param>
    /// <param name="end">End of the period, UTC, exclusive.</param>
    /// <returns>The observations that overlap the period.</returns>
    private IQueryable<ArchivedAssignment> Within(DateTimeOffset start, DateTimeOffset end)
    {
        return thisDb.ArchivedAssignments.AsNoTracking().Where(a => a.Start < end && a.End > start);
    }

    /// <summary>Reads the whole archive, ordered by block.</summary>
    /// <returns>The archived observations, read one by one.</returns>
    public IAsyncEnumerable<ArchivedAssignment> ReadByBlock()
    {
        return thisDb.ArchivedAssignments.AsNoTracking().OrderBy(a => a.ObservationBlockId).AsAsyncEnumerable();
    }

    /// <summary>Reads the observations of the period, ordered by telescope and time.</summary>
    /// <param name="start">Start of the period, UTC.</param>
    /// <param name="end">End of the period, UTC, exclusive.</param>
    /// <returns>The archived observations, read one by one.</returns>
    public IAsyncEnumerable<ArchivedAssignment> ReadByTelescope(DateTimeOffset start, DateTimeOffset end)
    {
        return Within(start, end).OrderBy(a => a.TelescopeId).ThenBy(a => a.Start).AsAsyncEnumerable();
    }

    /// <summary>Reads the observations of the period, ordered by instrument and time.</summary>
    /// <param name="start">Start of the period, UTC.</param>
    /// <param name="end">End of the period, UTC, exclusive.</param>
    /// <returns>The archived observations, read one by one.</returns>
    public IAsyncEnumerable<ArchivedAssignment> ReadByInstrument(DateTimeOffset start, DateTimeOffset end)
    {
        return Within(start, end).OrderBy(a => a.InstrumentId).ThenBy(a => a.Start).AsAsyncEnumerable();
    }

    /// <summary>Saves the assignments in bulk.</summary>
    /// <param name="assignments">Assignments to save.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task CopyAsync(ArraySegment<ImportedAssignment> assignments, CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = (NpgsqlConnection)thisDb.Database.GetDbConnection();
        await using NpgsqlBinaryImporter importer = await connection.BeginBinaryImportAsync(CopySql, cancellationToken);
        importer.Timeout = CopyTimeout;
        foreach(ImportedAssignment assignment in assignments)
        {
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(assignment.BlockId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(assignment.TelescopeId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(assignment.InstrumentId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(assignment.Start, NpgsqlDbType.TimestampTz, cancellationToken);
            await importer.WriteAsync(assignment.End, NpgsqlDbType.TimestampTz, cancellationToken);
        }
        await importer.CompleteAsync(cancellationToken);
    }
    #endregion
}