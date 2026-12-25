using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Archive;
using NightPlanner.Planning.ScheduleImports;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Features.ScheduleImports.Run;

internal sealed class ArchiveStore(AppDbContext thisDb)
{
    #region Static
    private const string CopySql = """
        COPY archived_assignments (observation_block_id, telescope_id, instrument_id, start, "end") FROM STDIN (FORMAT BINARY)
        """;

    private static readonly TimeSpan CopyTimeout = TimeSpan.FromMinutes(5);
    #endregion

    #region Instance
    private IQueryable<ArchivedAssignment> Within(DateTimeOffset start, DateTimeOffset end)
    {
        return thisDb.ArchivedAssignments.AsNoTracking().Where(a => a.Start < end && a.End > start);
    }
    public IAsyncEnumerable<ArchivedAssignment> ReadByBlock()
    {
        return thisDb.ArchivedAssignments.AsNoTracking().OrderBy(a => a.ObservationBlockId).AsAsyncEnumerable();
    }
    public IAsyncEnumerable<ArchivedAssignment> ReadByTelescope(DateTimeOffset start, DateTimeOffset end)
    {
        return Within(start, end).OrderBy(a => a.TelescopeId).ThenBy(a => a.Start).AsAsyncEnumerable();
    }
    public IAsyncEnumerable<ArchivedAssignment> ReadByInstrument(DateTimeOffset start, DateTimeOffset end)
    {
        return Within(start, end).OrderBy(a => a.InstrumentId).ThenBy(a => a.Start).AsAsyncEnumerable();
    }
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